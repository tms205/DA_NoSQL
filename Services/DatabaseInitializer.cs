using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Neo4j.Driver;
using VietFilm.Infrastructure;
using VietFilm.Models;

namespace VietFilm.Services;

public sealed class DatabaseInitializer(
    MongoContext db,
    CassandraContext cassandra,
    IDriver neo4j,
    IOptions<DatabaseSettings> options,
    IServiceScopeFactory scopeFactory,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await ApplyMongoValidatorsAsync(cancellationToken);
        await CreateIndexesAsync(cancellationToken);

        try { await cassandra.GetSessionAsync(); }
        catch (Exception ex) { logger.LogWarning(ex, "Cassandra chưa sẵn sàng lúc khởi động; hệ thống sẽ tự kết nối lại khi có request."); }

        try
        {
            await using var session = neo4j.AsyncSession();
            await session.RunAsync("CREATE CONSTRAINT movie_id IF NOT EXISTS FOR (m:Movie) REQUIRE m.id IS UNIQUE");
            await session.RunAsync("CREATE CONSTRAINT user_id IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE");
            await session.RunAsync("CREATE CONSTRAINT genre_name IF NOT EXISTS FOR (g:Genre) REQUIRE g.name IS UNIQUE");
            await session.RunAsync("CREATE CONSTRAINT person_name IF NOT EXISTS FOR (p:Person) REQUIRE p.name IS UNIQUE");
        }
        catch (Exception ex) { logger.LogWarning(ex, "Neo4j chưa sẵn sàng lúc khởi động."); }

        await SeedAsync(cancellationToken);
        logger.LogInformation("VietFilm database initialization completed");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task ApplyMongoValidatorsAsync(CancellationToken ct)
    {
        var validators = new Dictionary<string, BsonDocument>
        {
            ["movies"] = new BsonDocument("$jsonSchema", new BsonDocument
            {
                { "bsonType", "object" },
                { "required", new BsonArray { "title", "slug", "releaseYear", "published" } },
                { "properties", new BsonDocument
                    {
                        { "title", new BsonDocument { { "bsonType", "string" }, { "minLength", 1 } } },
                        { "slug", new BsonDocument { { "bsonType", "string" }, { "minLength", 1 } } },
                        { "releaseYear", new BsonDocument { { "bsonType", "int" }, { "minimum", 1950 }, { "maximum", 2100 } } },
                        { "runtimeMinutes", new BsonDocument { { "bsonType", "int" }, { "minimum", 1 } } },
                        { "published", new BsonDocument { { "bsonType", "bool" } } },
                        { "genres", new BsonDocument { { "bsonType", "array" } } }
                    }
                }
            }),
            ["users"] = new BsonDocument("$jsonSchema", new BsonDocument
            {
                { "bsonType", "object" },
                { "required", new BsonArray { "username", "email", "passwordHash", "role", "status" } },
                { "properties", new BsonDocument
                    {
                        { "username", new BsonDocument { { "bsonType", "string" }, { "minLength", 3 } } },
                        { "email", new BsonDocument { { "bsonType", "string" }, { "minLength", 5 } } },
                        { "role", new BsonDocument { { "enum", new BsonArray { "user", "admin" } } } },
                        { "status", new BsonDocument { { "enum", new BsonArray { "active", "locked" } } } }
                    }
                }
            }),
            ["reviews"] = new BsonDocument("$jsonSchema", new BsonDocument
            {
                { "bsonType", "object" },
                { "required", new BsonArray { "movieId", "userId", "rating", "content", "status" } },
                { "properties", new BsonDocument
                    {
                        { "movieId", new BsonDocument { { "bsonType", "objectId" } } },
                        { "userId", new BsonDocument { { "bsonType", "objectId" } } },
                        { "rating", new BsonDocument { { "bsonType", "int" }, { "minimum", 1 }, { "maximum", 5 } } },
                        { "status", new BsonDocument { { "enum", new BsonArray { "pending", "approved", "hidden" } } } }
                    }
                }
            })
        };

        var existingNames = await (await db.Database.ListCollectionNamesAsync(cancellationToken: ct)).ToListAsync(ct);
        foreach (var (collectionName, schema) in validators)
        {
            try
            {
                if (!existingNames.Contains(collectionName))
                {
                    await db.Database.CreateCollectionAsync(collectionName, cancellationToken: ct);
                }
                await db.Database.RunCommandAsync<BsonDocument>(new BsonDocument
                {
                    { "collMod", collectionName },
                    { "validator", schema },
                    { "validationLevel", "moderate" },
                    { "validationAction", "error" }
                }, cancellationToken: ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không thể áp dụng $jsonSchema validator cho collection {Collection}", collectionName);
            }
        }
    }

    private async Task CreateIndexesAsync(CancellationToken ct)
    {
        await db.Movies.Indexes.CreateOneAsync(
            new CreateIndexModel<Movie>(Builders<Movie>.IndexKeys.Ascending(x => x.Slug), new CreateIndexOptions { Unique = true }),
            cancellationToken: ct);
        await db.Movies.Indexes.CreateManyAsync([
            new CreateIndexModel<Movie>(
                Builders<Movie>.IndexKeys.Text(x => x.Title).Text(x => x.Director).Text("cast.name").Text(x => x.Summary),
                new CreateIndexOptions
                {
                    Background = true,
                    Weights = new BsonDocument { { "title", 10 }, { "director", 5 }, { "cast.name", 4 }, { "summary", 1 } }
                }),
            new CreateIndexModel<Movie>(Builders<Movie>.IndexKeys.Ascending(x => x.Published).Descending(x => x.CreatedAt)),
            new CreateIndexModel<Movie>(Builders<Movie>.IndexKeys.Ascending(x => x.Published).Descending(x => x.AverageRating).Descending(x => x.ReviewCount)),
            new CreateIndexModel<Movie>(Builders<Movie>.IndexKeys.Ascending(x => x.Published).Descending(x => x.ViewCount)),
            new CreateIndexModel<Movie>(Builders<Movie>.IndexKeys.Ascending(x => x.Published).Ascending(x => x.ReleaseYear).Ascending(x => x.Type).Ascending(x => x.Genres))
        ], cancellationToken: ct);
        await db.Users.Indexes.CreateManyAsync([
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.Username), new CreateIndexOptions { Unique = true }),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.Email), new CreateIndexOptions { Unique = true })
        ], cancellationToken: ct);
        await db.Reviews.Indexes.CreateManyAsync([
            new CreateIndexModel<Review>(Builders<Review>.IndexKeys.Ascending(x => x.MovieId).Ascending(x => x.UserId), new CreateIndexOptions { Unique = true }),
            new CreateIndexModel<Review>(Builders<Review>.IndexKeys.Ascending(x => x.MovieId).Ascending(x => x.Status).Descending(x => x.CreatedAt)),
            new CreateIndexModel<Review>(Builders<Review>.IndexKeys.Ascending(x => x.Status).Descending(x => x.CreatedAt))
        ], cancellationToken: ct);
    }

    private static readonly (string Email, string Username, string FullName)[] SampleUsers =
    [
        ("demo@vietfilm.vn", "demo", "Nguyễn Minh Anh"),
        ("tranhung@vietfilm.vn", "tranhung", "Trần Quốc Hùng"),
        ("lethao@vietfilm.vn", "lethao", "Lê Phương Thảo"),
        ("phamdung@vietfilm.vn", "phamdung", "Phạm Tiến Dũng"),
        ("hoangmai@vietfilm.vn", "hoangmai", "Hoàng Tuyết Mai"),
        ("vunam@vietfilm.vn", "vunam", "Vũ Hải Nam"),
        ("doanlinh@vietfilm.vn", "doanlinh", "Đoàn Khánh Linh"),
        ("buituan@vietfilm.vn", "buituan", "Bùi Anh Tuấn"),
        ("dangngoc@vietfilm.vn", "dangngoc", "Đặng Bích Ngọc"),
        ("nguyenkhoa@vietfilm.vn", "nguyenkhoa", "Nguyễn Đăng Khoa"),
        ("phanha@vietfilm.vn", "phanha", "Phan Thu Hà"),
        ("vothanh@vietfilm.vn", "vothanh", "Võ Thanh Trúc"),
        ("dinhlong@vietfilm.vn", "dinhlong", "Đinh Hoàng Long"),
        ("truongmy@vietfilm.vn", "truongmy", "Trương Trà My"),
        ("ngothang@vietfilm.vn", "ngothang", "Ngô Đức Thắng"),
        ("lamchi@vietfilm.vn", "lamchi", "Lâm Kim Chi")
    ];

    private static readonly (string Title, string Content)[] ReviewPool =
    [
        ("Quá đỗi xúc động", "Diễn xuất của dàn diễn viên quá tuyệt vời, từng khung hình đều mang lại cảm xúc sâu lắng."),
        ("Một tác phẩm chỉn chu", "Kịch bản chặt chẽ, âm nhạc xuất sắc, rất xứng đáng để ra rạp thưởng thức."),
        ("Hình ảnh và bối cảnh đỉnh cao", "Góc quay mãn nhãn, phục dựng bối cảnh vô cùng công phu và chân thật."),
        ("Phim Việt ngày càng tiến bộ", "Rất bất ngờ về chất lượng, cốt truyện lôi cuốn và thông điệp nhân văn ý nghĩa."),
        ("Chạm đến trái tim người xem", "Xem mà rưng rưng nước mắt, tình cảm gia đình được khắc họa chân thật và xúc động."),
        ("Kịch bản thông minh, cuốn hút", "Cốt truyện bất ngờ, nhiều tình tiết thắt mở khéo léo giữ chân khán giả đến phút cuối."),
        ("Âm nhạc nâng tầm cảm xúc", "Những bản nhạc cất lên đúng thời điểm làm tăng sức nặng cho câu chuyện."),
        ("Diễn xuất tròn vai", "Dàn diễn viên hợp vai, tương tác tự nhiên và có chiều sâu nội tâm."),
        ("Giải trí rất tốt", "Hài hước duyên dáng, nhiều tiếng cười nhưng vẫn đọng lại bài học sâu sắc."),
        ("Đậm chất văn hóa Việt", "Các chi tiết văn hóa truyền thống được lồng ghép rất tinh tế và tự hào."),
        ("Hành động mãn nhãn", "Tiết tấu nhanh, gay cấn từ đầu đến cuối, các pha cận chiến rất chân thật."),
        ("Không khí rùng rợn, ám ảnh", "Xây dựng bầu không khí u ám xuất sắc, không phụ thuộc vào jumpscare rẻ tiền."),
        ("Một góc nhìn mới lạ", "Khai thác đề tài quen thuộc nhưng bằng lăng kính hiện đại và táo bạo."),
        ("Rất đáng để xem lại", "Nhiều tầng ý nghĩa mà phải xem lại lần hai mới cảm nhận hết được."),
        ("Ấn tượng với hồi kết", "Cái kết giàu dư ba, để lại nhiều suy ngẫm cho người xem sau khi rời rạp."),
        ("Nhịp phim hơi chậm", "Phần đầu hơi dàn trải nhưng nửa sau cao trào bù lại rất tốt."),
        ("Tạm ổn, có thể làm tốt hơn", "Ý tưởng hay nhưng triển khai một vài phân đoạn chưa thực sự mượt mà."),
        ("Tuyệt phẩm điện ảnh Việt", "Một trong những bộ phim hay nhất của điện ảnh Việt Nam những năm gần đây.")
    ];

    private async Task SeedAsync(CancellationToken ct)
    {
        var settings = options.Value;
        var admin = await EnsureUserAsync(settings.AdminEmail, "admin", "Quản trị VietFilm", settings.AdminPassword, "admin", ct);

        // Only run full sample seeding when the movies collection is empty so restarts never overwrite user edits or restored backups.
        var existingMovies = await db.Movies.CountDocumentsAsync(Builders<Movie>.Filter.Empty, cancellationToken: ct);
        if (existingMovies > 0)
        {
            logger.LogInformation("Đã có {Count} phim trong MongoDB; bỏ qua bước seed dữ liệu mẫu.", existingMovies);
            return;
        }

        var users = new List<User>();
        foreach (var u in SampleUsers)
        {
            var user = await EnsureUserAsync(u.Email, u.Username, u.FullName, "12345678", "user", ct);
            users.Add(user);
        }

        var samples = SampleMovies();
        using var scope = scopeFactory.CreateScope();
        var graph = scope.ServiceProvider.GetRequiredService<GraphService>();
        var movieService = scope.ServiceProvider.GetRequiredService<MovieService>();
        var activity = scope.ServiceProvider.GetRequiredService<ActivityService>();
        var cache = scope.ServiceProvider.GetRequiredService<CacheService>();
        var savedMovies = new List<Movie>();

        for (int i = 0; i < samples.Count; i++)
        {
            var movie = samples[i];
            movie.ViewCount = 120 + (samples.Count - i) * 35;
            movie.CreatedAt = DateTime.UtcNow.AddDays(-(samples.Count - i));
            movie.UpdatedAt = movie.CreatedAt;
            await db.Movies.InsertOneAsync(movie, cancellationToken: ct);
            savedMovies.Add(movie);
            try { await graph.SyncMovieAsync(movie); }
            catch (Exception ex) { logger.LogWarning(ex, "Không thể đồng bộ phim mẫu {Slug} sang Neo4j", movie.Slug); }
        }

        // Seed 200 diverse reviews distributed across all 18 movies
        var adminOid = ObjectId.Parse(admin.Id);
        int reviewIndex = 0;
        var now = DateTime.UtcNow;

        for (int m = 0; m < savedMovies.Count; m++)
        {
            var movie = savedMovies[m];
            var mOid = ObjectId.Parse(movie.Id);
            int countForMovie = (m < 2) ? 12 : 11;

            for (int k = 0; k < countForMovie; k++)
            {
                int uIdx = (m * 3 + k) % users.Count;
                var user = users[uIdx];
                var uOid = ObjectId.Parse(user.Id);

                int rating = ((m * 3 + uIdx * 7) % 5) switch
                {
                    0 => 5,
                    1 => 4,
                    2 => 5,
                    3 => 3,
                    _ => 4
                };
                if ((m * 5 + uIdx) % 19 == 0) rating = 2;

                string status;
                ObjectId? modBy = null;
                DateTime? modAt = null;
                var reviewDate = now.AddDays(-(reviewIndex % 85 + 1)).AddHours(-(reviewIndex % 23)).AddMinutes(-(reviewIndex % 59));

                if (reviewIndex % 18 == 0)
                {
                    status = "pending";
                }
                else if (reviewIndex % 37 == 0)
                {
                    status = "hidden";
                    modBy = adminOid;
                    modAt = reviewDate.AddHours(2);
                }
                else
                {
                    status = "approved";
                    modBy = adminOid;
                    modAt = reviewDate.AddHours(1);
                }

                var template = ReviewPool[reviewIndex % ReviewPool.Length];
                var revUpdate = Builders<Review>.Update
                    .Set(x => x.Rating, rating)
                    .Set(x => x.Title, template.Title)
                    .Set(x => x.Content, template.Content)
                    .Set(x => x.Status, status)
                    .Set(x => x.ModeratedBy, modBy)
                    .Set(x => x.ModeratedAt, modAt)
                    .Set(x => x.UpdatedAt, reviewDate)
                    .SetOnInsert(x => x.CreatedAt, reviewDate);

                await db.Reviews.UpdateOneAsync(
                    x => x.MovieId == mOid && x.UserId == uOid,
                    revUpdate,
                    new UpdateOptions { IsUpsert = true },
                    ct);

                if (status == "approved")
                {
                    try { await graph.RecordPreferenceAsync(user.Id, movie.Id, "RATED", rating); }
                    catch (Exception ex) { logger.LogWarning(ex, "Không thể ghi RATED mẫu vào Neo4j"); }
                }
                reviewIndex++;
            }

            // Give favorite likes to multiple users so 4-hop peer collaborative filtering has rich signal
            for (int f = 0; f < 3; f++)
            {
                int favUserIdx = (m * 2 + f) % users.Count;
                var favUser = users[favUserIdx];
                await db.Users.UpdateOneAsync(x => x.Id == favUser.Id, Builders<User>.Update.AddToSet(x => x.FavoriteMovieIds, mOid), cancellationToken: ct);
                try { await graph.RecordPreferenceAsync(favUser.Id, movie.Id, "LIKES"); }
                catch (Exception ex) { logger.LogWarning(ex, "Không thể ghi LIKES mẫu vào Neo4j"); }
            }

            await movieService.RecalculateRatingAsync(mOid);

            // Seed initial Cassandra view & activity logs over recent 5 days
            var seedUser = users[m % users.Count];
            await activity.LogMovieViewAsync(seedUser.Id, movie.Id, now.AddDays(-(m % 5)).AddHours(-(m % 6)));
        }

        await activity.LogAsync(users[0].Id, "LOGIN", metadata: new { source = "seed" }, timestamp: now.AddMinutes(-30));
        try
        {
            await cache.SyncLeaderboardAsync(savedMovies.Select(x => (x.Id, x.ViewCount)));
            await cache.InvalidateHomeAsync();
        }
        catch (Exception ex) { logger.LogWarning(ex, "Không thể đồng bộ leaderboard mẫu vào Redis"); }
    }

    private async Task<User> EnsureUserAsync(string email, string username, string name, string password, string role, CancellationToken ct)
    {
        var current = await db.Users.Find(x => x.Email == email || x.Username == username).FirstOrDefaultAsync(ct);
        if (current is not null) return current;

        var user = new User
        {
            Username = username,
            Email = email,
            FullName = name,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, 12),
            Role = role,
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await db.Users.InsertOneAsync(user, cancellationToken: ct);
        return user;
    }

    private static List<Movie> SampleMovies() =>
    [
        Make("Mai","mai","Mai, một người phụ nữ làm nghề massage, tình cờ gặp Dương và bước vào mối tình khiến cô lần đầu dám sống cho chính mình.",2024,131,["Tâm lý","Tình cảm"],"Trấn Thành",["Phương Anh Đào","Tuấn Trần","Hồng Đào"],"IOco8EYgxx4"),
        Make("Đất Rừng Phương Nam","dat-rung-phuong-nam","Hành trình phiêu lưu của cậu bé An qua miền Tây Nam Bộ hào sảng, nơi tình người và lòng yêu nước cùng lớn lên giữa thiên nhiên phương Nam.",2023,110,["Phiêu lưu","Lịch sử"],"Nguyễn Quang Dũng",["Hạo Khang","Tuấn Trần","Trấn Thành"],"yrMDJduy4wI"),
        Make("Mắt Biếc","mat-biec","Chuyện tình đơn phương kéo dài nhiều năm của Ngạn dành cho Hà Lan, từ làng Đo Đo đến phố thị, qua những ký ức dịu dàng và day dứt.",2019,117,["Tình cảm","Chính kịch"],"Victor Vũ",["Trần Nghĩa","Trúc Anh","Khánh Vân"],"ITlQ0oU7tDA"),
        Make("Hai Phượng","hai-phuong","Một người mẹ từng có quá khứ giang hồ dấn thân vào cuộc truy đuổi nghẹt thở để giải cứu con gái khỏi đường dây bắt cóc.",2019,98,["Hành động","Tội phạm"],"Lê Văn Kiệt",["Ngô Thanh Vân","Mai Cát Vi","Phan Thanh Nhiên"],"THXPCF6UHh8"),
        Make("Bố Già","bo-gia","Câu chuyện đời thường về tình cha con trong một xóm lao động Sài Gòn, nơi khác biệt thế hệ va vào tình thân sâu nặng.",2021,128,["Gia đình","Hài","Chính kịch"],"Trấn Thành, Vũ Ngọc Đãng",["Trấn Thành","Tuấn Trần","Ngọc Giàu"],"jluSu8Rw6YE"),
        Make("Tôi Thấy Hoa Vàng Trên Cỏ Xanh","toi-thay-hoa-vang-tren-co-xanh","Tuổi thơ của hai anh em Thiều và Tường tại một làng quê nghèo miền Trung, trong trẻo nhưng không thiếu những đổ vỡ đầu đời.",2015,103,["Gia đình","Tâm lý"],"Victor Vũ",["Thịnh Vinh","Trọng Khang","Thanh Mỹ"],"wmjiCP6R-7I"),
        Make("Song Lang","song-lang","Cuộc gặp gỡ giữa một tay đòi nợ và kép chính cải lương mở ra tình bạn đặc biệt trong Sài Gòn thập niên 1980.",2018,101,["Chính kịch","Nghệ thuật"],"Leon Lê",["Liên Bỉnh Phát","Isaac"],"7Fo_SD81-08"),
        Make("Tiệc Trăng Máu","tiec-trang-mau","Một nhóm bạn lâu năm biến bữa tối thành trò chơi công khai điện thoại, để rồi từng bí mật và mối quan hệ bị đặt lên bàn cân.",2020,118,["Tâm lý","Hài đen"],"Nguyễn Quang Dũng",["Thái Hòa","Thu Trang","Kiều Minh Tuấn"],"PqNGHKLyPD0"),
        Make("Nhà Bà Nữ","nha-ba-nu","Ba thế hệ sống trong một gia đình làm nghề bán bánh canh cua liên tục va chạm vì tình yêu, kỳ vọng và những bí mật không dễ nói thành lời.",2023,102,["Gia đình","Hài","Tâm lý"],"Trấn Thành",["Lê Giang","Uyển Ân","Song Luân","Trấn Thành"],"IkaP0KJWTsQ"),
        Make("Lật Mặt 7: Một Điều Ước","lat-mat-7-mot-dieu-uoc","Khi người mẹ già gặp biến cố, năm người con ở những miền đất khác nhau phải đối diện với trách nhiệm gia đình và tình thương từng bị bỏ quên.",2024,138,["Gia đình","Tâm lý"],"Lý Hải",["Thanh Hiền","Trương Minh Cường","Đinh Y Nhung","Quách Ngọc Tuyên"],"d1ZHdosjNX8"),
        Make("Em Và Trịnh","em-va-trinh","Những lát cắt về cuộc đời, âm nhạc và các nàng thơ của Trịnh Công Sơn được kể qua hai giai đoạn tuổi trẻ và trung niên của người nhạc sĩ.",2022,136,["Tiểu sử","Âm nhạc","Tình cảm"],"Phan Gia Nhật Linh",["Trần Lực","Avin Lu","Bùi Lan Hương","Hoàng Hà"],"BoLcxRpylpA"),
        Make("Tro Tàn Rực Rỡ","tro-tan-ruc-ro","Ba người phụ nữ ở một xóm nghèo miền Tây đi qua yêu thương, tổn thương và hy vọng bên những người đàn ông mang nhiều vết nứt trong tâm hồn.",2022,117,["Tâm lý","Tình cảm"],"Bùi Thạc Chuyên",["Phương Anh Đào","Juliet Bảo Ngọc Doling","Lê Công Hoàng","Quang Tuấn"],"Sx0gdaeeGi4"),
        Make("Người Vợ Cuối Cùng","nguoi-vo-cuoi-cung","Linh, người vợ thứ ba của một viên quan tri huyện thời Nguyễn, tình cờ gặp lại người yêu thuở nhỏ và bị cuốn vào chuỗi biến cố thay đổi số phận.",2023,132,["Cổ trang","Tâm lý","Tình cảm"],"Victor Vũ",["Kaity Nguyễn","Thuận Nguyễn","Quang Thắng","Kim Oanh"],"cpAESa3yUyw"),
        Make("Ròm","rom","Cậu bé làm nghề cò đề len lỏi qua một khu chung cư cũ ở Sài Gòn, nơi những người lao động nghèo gửi hy vọng đổi đời vào các con số may rủi.",2019,79,["Chính kịch","Tội phạm"],"Trần Thanh Huy",["Trần Anh Khoa","Anh Tú Wilson","Wowy","Cát Phượng"],"NR_CX7zdUUA"),
        Make("Cám","cam","Dị bản kinh dị của truyện Tấm Cám kể về cô gái mang khuôn mặt dị dạng, lời nguyền truyền đời và bi kịch nảy sinh trong một gia đình quyền thế.",2024,122,["Kinh dị","Cổ trang"],"Trần Hữu Tấn",["Lâm Thanh Mỹ","Rima Thanh Vy","Thúy Diễm","Quốc Cường"],"vYNEJubb_DM"),
        Make("Ma Da","ma-da","Một người phụ nữ làm nghề vớt xác trên sông phải đối đầu oan hồn ma da để giải cứu con gái và lần theo bí mật dưới vùng nước tối.",2024,94,["Kinh dị","Tâm linh"],"Nguyễn Hữu Hoàng",["Việt Hương","Dạ Chúc","Trung Dân","Thành Lộc"],"l0E3vhaG9i4"),
        Make("Làm Giàu Với Ma","lam-giau-voi-ma","Một thanh niên mê cờ bạc bắt tay với hồn ma để kiếm tiền, nhưng bản giao kèo kỳ lạ dần kéo anh về với tình thân và những món nợ không thể trả bằng tiền.",2024,113,["Hài","Gia đình","Tâm linh"],"Nguyễn Nhật Trung",["Hoài Linh","Tuấn Trần","Diệp Bảo Ngọc","Lê Giang"],"t00odRlJh_A"),
        Make("Gặp Lại Chị Bầu","gap-lai-chi-bau","Một chàng trai bất ngờ trở về quá khứ và gặp nhóm bạn trong khu nhà trọ, từ đó học cách trân trọng tình yêu, gia đình và cơ hội làm lại cuộc đời.",2024,114,["Hài","Tình cảm","Gia đình"],"Nhất Trung",["Anh Tú","Diệu Nhi","Lê Giang","Ngọc Phước"],"3Y4j_lZhtB4")
    ];

    private static Movie Make(string title, string slug, string summary, int year, int runtime, string[] genres, string director, string[] cast, string trailerVideoId) => new()
    {
        Title = title, Slug = slug, Summary = summary, ReleaseYear = year, RuntimeMinutes = runtime, Genres = [.. genres], Director = director,
        Cast = cast.Select(x => new Person { Name = x }).ToList(),
        PosterUrl = $"/media/poster/{slug}.jpg",
        BannerUrl = $"/media/banner/{slug}.jpg",
        TrailerUrl = $"https://www.youtube.com/watch?v={trailerVideoId}", Published = true
    };
}
