// Chạy: mongosh mongodb://localhost:27018/vietfilm database/mongodb/queries.mongosh.js
use('vietfilm');

// 1. CRUD cơ bản (Create, Read, Update, Delete) trên collection movies
db.movies.insertOne({
  title: 'Phim Demo CRUD',
  slug: 'phim-demo-crud',
  summary: 'Bản ghi minh họa thao tác CRUD trong mongosh.',
  releaseYear: 2026,
  runtimeMinutes: 105,
  type: 'movie',
  genres: ['Tâm lý', 'Chính kịch'],
  director: 'Đạo diễn Demo',
  cast: [{ name: 'Diễn viên A', role: '', photoUrl: '' }],
  posterUrl: '/media/poster/phim-demo-crud.svg',
  bannerUrl: '/media/banner/phim-demo-crud.svg',
  trailerUrl: '',
  published: true,
  averageRating: 0,
  reviewCount: 0,
  viewCount: 0,
  createdAt: new Date(),
  updatedAt: new Date()
});

db.movies.findOne({ slug: 'phim-demo-crud' });

db.movies.updateOne(
  { slug: 'phim-demo-crud' },
  { $inc: { viewCount: 1 }, $set: { updatedAt: new Date() } }
);

db.movies.deleteOne({ slug: 'phim-demo-crud' });

// 2. Cơ bản: lọc phim theo thể loại và năm, sắp xếp mới nhất.
db.movies.find({ published: true, genres: 'Tình cảm', releaseYear: { $gte: 2019 } }).sort({ releaseYear: -1 });

// 3. Tìm kiếm toàn văn theo text index (title, director, cast.name, summary).
db.movies.find({ $text: { $search: 'Victor Vũ' }, published: true }, { score: { $meta: 'textScore' }, title: 1 }).sort({ score: { $meta: 'textScore' } });

// 4. Nâng cao: thống kê phim theo thể loại, điểm trung bình và tổng lượt xem.
db.movies.aggregate([
  { $match: { published: true } },
  { $unwind: '$genres' },
  { $group: { _id: '$genres', totalMovies: { $sum: 1 }, avgRating: { $avg: '$averageRating' }, totalViews: { $sum: '$viewCount' } } },
  { $sort: { totalViews: -1 } }
]);

// 5. Nâng cao: ghép đánh giá đã duyệt với người dùng và phim.
db.reviews.aggregate([
  { $match: { status: 'approved' } },
  { $lookup: { from: 'users', localField: 'userId', foreignField: '_id', as: 'user' } },
  { $lookup: { from: 'movies', localField: 'movieId', foreignField: '_id', as: 'movie' } },
  { $unwind: '$user' }, { $unwind: '$movie' },
  { $project: { _id: 0, user: '$user.fullName', movie: '$movie.title', rating: 1, content: 1 } }
]);
