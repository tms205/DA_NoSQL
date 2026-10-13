// Chạy: mongosh mongodb://localhost:27017/vietfilm database/mongodb/queries.mongosh.js
use('vietfilm');

// Cơ bản: lọc phim theo thể loại và năm, sắp xếp mới nhất.
db.movies.find({ published: true, genres: 'Tình cảm', releaseYear: { $gte: 2019 } }).sort({ releaseYear: -1 });

// Tìm kiếm toàn văn theo tên phim, đạo diễn, diễn viên hoặc nội dung.
db.movies.find({ $text: { $search: 'Victor Vũ' }, published: true }, { score: { $meta: 'textScore' }, title: 1 }).sort({ score: { $meta: 'textScore' } });

// Nâng cao: thống kê phim theo thể loại, điểm trung bình và tổng lượt xem.
db.movies.aggregate([
  { $match: { published: true } },
  { $unwind: '$genres' },
  { $group: { _id: '$genres', totalMovies: { $sum: 1 }, avgRating: { $avg: '$averageRating' }, totalViews: { $sum: '$viewCount' } } },
  { $sort: { totalViews: -1 } }
]);

// Nâng cao: ghép đánh giá đã duyệt với người dùng và phim.
db.reviews.aggregate([
  { $match: { status: 'approved' } },
  { $lookup: { from: 'users', localField: 'userId', foreignField: '_id', as: 'user' } },
  { $lookup: { from: 'movies', localField: 'movieId', foreignField: '_id', as: 'movie' } },
  { $unwind: '$user' }, { $unwind: '$movie' },
  { $project: { _id: 0, user: '$user.fullName', movie: '$movie.title', rating: 1, content: 1 } }
]);
