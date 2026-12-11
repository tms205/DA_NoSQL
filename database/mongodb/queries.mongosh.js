// ============================================================================
// VIETFILM NoSQL - TỔNG HỢP TOÀN BỘ TRUY VẤN MONGODB (MONGOSH / COMPASS)
// Cách chạy toàn bộ file đọc/demo an toàn trên Docker MongoDB (cổng 27018):
//   mongosh mongodb://localhost:27018/vietfilm database/mongodb/queries.mongosh.js
// ============================================================================

use('vietfilm');

// ----------------------------------------------------------------------------
// PHẦN 1: KIỂM TRA CẤU TRÚC, HEALTH, JSON SCHEMA VALIDATOR & 11 CHỈ MỤC
// ----------------------------------------------------------------------------

// 1.1. Ping kiểm tra kết nối & thống kê tổng quan DB
db.adminCommand({ ping: 1 });
db.stats();

// 1.2. Xem danh sách collections kèm $jsonSchema validator đã gắn (collMod)
db.getCollectionInfos({ name: { $in: ['movies', 'users', 'reviews'] } });

// 1.3. Áp dụng $jsonSchema Validator mức server (trùng khớp DatabaseInitializer.cs)
db.runCommand({
  collMod: 'reviews',
  validator: {
    $jsonSchema: {
      bsonType: 'object',
      required: ['movieId', 'userId', 'rating', 'content', 'status'],
      properties: {
        movieId: { bsonType: 'objectId' },
        userId: { bsonType: 'objectId' },
        rating: { bsonType: 'int', minimum: 1, maximum: 5 },
        status: { enum: ['pending', 'approved', 'hidden'] }
      }
    }
  },
  validationLevel: 'moderate',
  validationAction: 'error'
});

// 1.4. Kiểm tra toàn bộ 11 chỉ mục trên 3 collections
db.movies.getIndexes();
db.users.getIndexes();
db.reviews.getIndexes();

// 1.5. Đếm số lượng bản ghi hiện có
({
  movies: db.movies.countDocuments({}),
  users: db.users.countDocuments({}),
  reviews: db.reviews.countDocuments({}),
  pendingReviews: db.reviews.countDocuments({ status: 'pending' })
});

// ----------------------------------------------------------------------------
// PHẦN 2: THAO TÁC CRUD CƠ BẢN & CẬP NHẬT NGUYÊN TỬ (ATOMIC OPERATORS)
// ----------------------------------------------------------------------------

// 2.1. CREATE (insertOne) - Thêm một bộ phim mới có nhúng genres & cast
const demoMovieRes = db.movies.insertOne({
  title: 'Phim Demo CRUD NoSQL',
  slug: 'phim-demo-crud-nosql',
  summary: 'Tài liệu minh họa thao tác CRUD và atomic update trên MongoDB.',
  releaseYear: 2026,
  runtimeMinutes: 112,
  type: 'movie',
  genres: ['Tâm lý', 'Chính kịch'],
  director: 'Đạo diễn Demo',
  cast: [
    { name: 'Diễn viên A', role: 'Vai chính', photoUrl: '' },
    { name: 'Diễn viên B', role: 'Vai phụ', photoUrl: '' }
  ],
  posterUrl: '/media/poster/phim-demo-crud-nosql.svg',
  bannerUrl: '/media/banner/phim-demo-crud-nosql.svg',
  trailerUrl: '',
  published: true,
  averageRating: 0,
  reviewCount: 0,
  viewCount: 0,
  createdAt: new Date(),
  updatedAt: new Date()
});

// 2.2. READ (findOne với Projection) - Đọc phim theo slug unique index
db.movies.findOne(
  { slug: 'phim-demo-crud-nosql' },
  { title: 1, slug: 1, genres: 1, viewCount: 1, published: 1 }
);

// 2.3. UPDATE nguyên tử ($inc, $set, $addToSet, $pull)
// - Tăng viewCount nguyên tử (+1) khi xem chi tiết phim (MoviesController.Detail)
db.movies.updateOne(
  { _id: demoMovieRes.insertedId },
  { $inc: { viewCount: 1 }, $set: { updatedAt: new Date() } }
);

// - Thêm/bỏ phim yêu thích nguyên tử trong mảng users.favoriteMovieIds (MoviesController.Favorite)
const demoUser = db.users.findOne({ username: 'demo' });
if (demoUser) {
  db.users.updateOne(
    { _id: demoUser._id },
    { $addToSet: { favoriteMovieIds: demoMovieRes.insertedId } }
  );
  db.users.updateOne(
    { _id: demoUser._id },
    { $pull: { favoriteMovieIds: demoMovieRes.insertedId } }
  );
}

// 2.4. UPSERT đánh giá với $setOnInsert (mỗi cặp movieId + userId chỉ có 1 review)
if (demoUser) {
  db.reviews.updateOne(
    { movieId: demoMovieRes.insertedId, userId: demoUser._id },
    {
      $set: {
        rating: 5,
        title: 'Đánh giá thử nghiệm',
        content: 'Nội dung đánh giá minh họa Upsert với unique compound index.',
        status: 'pending',
        moderatedBy: null,
        moderatedAt: null,
        updatedAt: new Date()
      },
      $setOnInsert: { createdAt: new Date() }
    },
    { upsert: true }
  );

  // Kiểm duyệt đánh giá bằng findOneAndUpdate + returnDocument: 'after' (AdminController.ReviewModerate)
  const adminUser = db.users.findOne({ role: 'admin' });
  db.reviews.findOneAndUpdate(
    { movieId: demoMovieRes.insertedId, userId: demoUser._id },
    {
      $set: {
        status: 'approved',
        moderatedBy: adminUser ? adminUser._id : null,
        moderatedAt: new Date()
      }
    },
    { returnDocument: 'after' }
  );
}

// 2.5. DELETE dọn sạch dữ liệu demo (xóa phim + xóa review + $pull khỏi favoriteMovieIds)
db.reviews.deleteMany({ movieId: demoMovieRes.insertedId });
db.users.updateMany(
  { favoriteMovieIds: demoMovieRes.insertedId },
  { $pull: { favoriteMovieIds: demoMovieRes.insertedId } }
);
db.movies.deleteOne({ _id: demoMovieRes.insertedId });

// ----------------------------------------------------------------------------
// PHẦN 3: TRUY VẤN TÌM KIẾM, LỌC, PHÂN TRANG & SẮP XẾP (ỨNG DỤNG)
// ----------------------------------------------------------------------------

// 3.1. Trang chủ - 5 phim nổi bật theo điểm & số đánh giá (HomeController.Index)
db.movies.find(
  { published: true },
  { title: 1, slug: 1, averageRating: 1, reviewCount: 1, releaseYear: 1 }
).sort({ averageRating: -1, reviewCount: -1 }).limit(5).toArray();

// 3.2. Trang chủ - 8 phim mới cập nhật nhất (HomeController.Index)
db.movies.find(
  { published: true },
  { title: 1, slug: 1, releaseYear: 1, createdAt: 1 }
).sort({ createdAt: -1 }).limit(8).toArray();

// 3.3. Kho phim - Lọc đa điều kiện (Regex 3 trường + Thể loại + Năm + Phân trang 12 phim/trang)
db.movies.find({
  published: true,
  genres: 'Tình cảm',
  releaseYear: { $gte: 2019 },
  $or: [
    { title: /Mắt|Mai/i },
    { director: /Victor|Trấn Thành/i },
    { 'cast.name': /Tuấn Trần/i }
  ]
}, { title: 1, director: 1, genres: 1, releaseYear: 1, averageRating: 1 }).sort({ averageRating: -1, reviewCount: -1 }).skip(0).limit(12).toArray();

// 3.4. Kho phim - Lấy danh sách thể loại phân biệt (Distinct)
db.movies.distinct('genres', { published: true });

// 3.5. Tìm kiếm toàn văn ($text) kết hợp trọng số Weighted Text Index & textScore (MovieService.ListAsync sort=relevance)
db.movies.find(
  { $text: { $search: 'Victor Vũ' }, published: true },
  { score: { $meta: 'textScore' }, title: 1, director: 1, releaseYear: 1 }
).sort({ score: { $meta: 'textScore' } }).limit(12).toArray();

// 3.6. Truy vấn hàng loạt theo mảng ObjectId ($in) - tránh N+1 query (MovieService.DetailAsync)
const sampleMovieIds = db.movies.find({ published: true }, { _id: 1 }).limit(4).toArray().map(m => m._id);
db.movies.find(
  { _id: { $in: sampleMovieIds }, published: true },
  { title: 1, slug: 1, averageRating: 1 }
).toArray();

// ----------------------------------------------------------------------------
// PHẦN 4: 6 AGGREGATION PIPELINE NÂNG CAO (CHẠY TRỰC TIẾP TRONG ỨNG DỤNG & BÁO CÁO)
// ----------------------------------------------------------------------------

// 4.1. [APP] Tính lại điểm trung bình & số lượng đánh giá đã duyệt của 1 phim (MovieService.RecalculateRatingAsync)
const targetMovie = db.movies.findOne({ slug: 'mai' });
if (targetMovie) {
  db.reviews.aggregate([
    { $match: { movieId: targetMovie._id, status: 'approved' } },
    { $group: { _id: null, avgRating: { $avg: '$rating' }, reviewCount: { $sum: 1 } } }
  ]).toArray();
}

// 4.2. [APP] Thống kê số lượng phim, điểm TB và tổng lượt xem theo từng thể loại (MovieService.GetGenreStatsAsync)
db.movies.aggregate([
  { $match: { published: true } },
  { $unwind: '$genres' },
  {
    $group: {
      _id: '$genres',
      totalMovies: { $sum: 1 },
      avgRating: { $avg: '$averageRating' },
      totalViews: { $sum: '$viewCount' }
    }
  },
  { $addFields: { avgRating: { $round: ['$avgRating', 2] } } },
  { $sort: { totalMovies: -1, totalViews: -1 } }
]).toArray();

// 4.3. [APP] Thống kê phân bố điểm sao (1 sao -> 5 sao) của các đánh giá đã duyệt (MovieService.GetRatingDistributionAsync)
db.reviews.aggregate([
  { $match: { status: 'approved' } },
  { $group: { _id: '$rating', count: { $sum: 1 } } },
  { $sort: { _id: -1 } }
]).toArray();

// 4.4. [APP] $facet + $lookup + $unwind phân trang & ghép 3 collection cho trang Kiểm duyệt Admin (MovieService.GetAdminReviewsViaLookupAsync)
db.reviews.aggregate([
  { $match: { status: 'approved' } },
  {
    $facet: {
      total: [{ $count: 'count' }],
      items: [
        { $sort: { createdAt: -1 } },
        { $skip: 0 },
        { $limit: 5 },
        { $lookup: { from: 'users', localField: 'userId', foreignField: '_id', as: 'userDoc' } },
        { $lookup: { from: 'movies', localField: 'movieId', foreignField: '_id', as: 'movieDoc' } },
        { $unwind: { path: '$userDoc', preserveNullAndEmptyArrays: true } },
        { $unwind: { path: '$movieDoc', preserveNullAndEmptyArrays: true } },
        {
          $project: {
            _id: 0,
            user: '$userDoc.fullName',
            movie: '$movieDoc.title',
            rating: 1,
            title: 1,
            status: 1,
            createdAt: 1
          }
        }
      ]
    }
  }
]).toArray();

// 4.5. [NÂNG CAO] Thống kê Top Đạo diễn theo tổng lượt xem & điểm trung bình phim
db.movies.aggregate([
  { $match: { published: true } },
  {
    $group: {
      _id: '$director',
      movieCount: { $sum: 1 },
      avgRating: { $avg: '$averageRating' },
      totalViews: { $sum: '$viewCount' },
      movies: { $push: '$title' }
    }
  },
  { $addFields: { avgRating: { $round: ['$avgRating', 2] } } },
  { $sort: { totalViews: -1, avgRating: -1 } },
  { $limit: 10 }
]).toArray();

// 4.6. [NÂNG CAO] Thống kê tổng hợp số đánh giá theo trạng thái (approved / pending / hidden)
db.reviews.aggregate([
  { $group: { _id: '$status', count: { $sum: 1 }, avgRating: { $avg: '$rating' } } },
  { $addFields: { avgRating: { $round: ['$avgRating', 2] } } },
  { $sort: { count: -1 } }
]).toArray();

// ----------------------------------------------------------------------------
// PHẦN 5: PHÂN TÍCH KẾ HOẠCH THỰC THI (EXPLAIN EXECUTION STATS - IXSCAN vs COLLSCAN)
// ----------------------------------------------------------------------------

// 5.1. Kiểm chứng IXSCAN khi tìm bằng Weighted Text Index ($text)
db.movies.find({ $text: { $search: 'Victor Vũ' }, published: true }).explain('executionStats').executionStats;

// 5.2. Kiểm chứng IXSCAN khi sắp xếp nổi bật theo compound index {published:1, averageRating:-1, reviewCount:-1}
db.movies.find({ published: true }).sort({ averageRating: -1, reviewCount: -1 }).limit(5).explain('executionStats').executionStats;

// 5.3. Kiểm chứng IXSCAN khi lọc review đã duyệt theo phim {movieId:1, status:1, createdAt:-1}
if (targetMovie) {
  db.reviews.find({ movieId: targetMovie._id, status: 'approved' }).sort({ createdAt: -1 }).limit(50).explain('executionStats').executionStats;
}
