from pathlib import Path
from pptx import Presentation

ROOT = Path(__file__).resolve().parents[1]
PPTX_PATH = ROOT / "output" / "Slide_DoAn_VietFilm_NoSQL_CSharp_Final.pptx"

def update_slides():
    prs = Presentation(PPTX_PATH)

    # Slide 4: Document Database & Seed Data
    slide4 = prs.slides[3]
    for shape in slide4.shapes:
        if shape.has_text_frame:
            text = shape.text_frame.text
            if "Dữ liệu mẫu được seed" in text:
                shape.text_frame.text = (
                    "Dữ liệu mẫu được seed tự động: 18 phim Việt Nam kinh điển (poster/banner thật), "
                    "17 tài khoản, 200 đánh giá phân bố rộng. Unique index bảo vệ slug, email, username "
                    "và cặp movie với user trong review."
                )

    # Slide 5: Redis & Cassandra
    slide5 = prs.slides[4]
    # Update Redis entries:
    # Shape 4: cache:home -> cache:home & otp:*
    # Shape 5: JSON · TTL 5 phút -> Cache trang chủ (TTL 5p) · OTP đăng ký & quên mật khẩu (TTL 5p)
    # Shape 6: recent-searches -> reg-data & reset-token
    # Shape 7: -> Dữ liệu đăng ký tạm & Phiên đổi mật khẩu an toàn (TTL 10p)
    # Shape 8: leaderboard -> leaderboard & recent-searches
    # Shape 9: -> Sorted set lượt xem · Lịch sử tìm kiếm List (TTL 7 ngày)
    for shape in slide5.shapes:
        if shape.has_text_frame:
            t = shape.text_frame.text.strip()
            if t == "cache:home":
                shape.text_frame.text = "cache:home & otp:*"
            elif t == "JSON · TTL 5 phút":
                shape.text_frame.text = "Cache trang chủ (TTL 5p) · Mã OTP xác thực Email (TTL 5p)"
            elif "recent-searches:<userId>" in t:
                shape.text_frame.text = "reg-data & reset-token"
            elif "List tối đa 10 phần tử" in t:
                shape.text_frame.text = "Dữ liệu đăng ký tạm & Phiên đổi mật khẩu (TTL 10p)"
            elif t == "leaderboard:movies":
                shape.text_frame.text = "leaderboard & recent-searches"
            elif t == "Sorted set theo lượt xem":
                shape.text_frame.text = "Sorted set lượt xem · Lịch sử tìm kiếm (TTL 7 ngày)"

    # Slide 7: Demo Scope
    slide7 = prs.slides[6]
    for shape in slide7.shapes:
        if shape.has_text_frame:
            t = shape.text_frame.text.strip()
            if "Tìm và lọc phim · yêu thích" in t:
                shape.text_frame.text = (
                    "Tìm & lọc phim · Đăng ký OTP qua Email · Quên mật khẩu OTP 3 bước · "
                    "Đổi mật khẩu · Tải avatar từ máy tính · Trailer rạp chiếu YouTube siêu rộng · Đánh giá & Gợi ý Neo4j"
                )

    # Slide 9: Test Quality
    slide9 = prs.slides[8]
    for shape in slide9.shapes:
        if shape.has_text_frame:
            t = shape.text_frame.text.strip()
            if t == "15/15":
                shape.text_frame.text = "37/37"
            elif t == "xUnit đạt":
                shape.text_frame.text = "xUnit đạt (100%)"

    # Slide 10: 10-point Rubric Check
    slide10 = prs.slides[9]
    for shape in slide10.shapes:
        if shape.has_text_frame:
            t = shape.text_frame.text.strip()
            if "4 hệ NoSQL, gợi ý, cache, log, moderation" in t:
                shape.text_frame.text = "4 hệ NoSQL, OTP email, rạp chiếu YouTube, upload avatar, gợi ý, cache, log"
            elif "Seed, CRUD, truy vấn cơ bản và nâng cao" in t:
                shape.text_frame.text = "Seed 18 phim, 17 tài khoản, 200 review, CRUD, truy vấn cơ bản & nâng cao"
            elif "Word, PowerPoint, source, SRS, SDS, test, nhóm" in t:
                shape.text_frame.text = "Word, PowerPoint, source, 37 test xUnit, SRS, SDS, test, nhóm"

    prs.save(PPTX_PATH)
    print(f"Successfully updated PowerPoint presentation at: {PPTX_PATH}")

if __name__ == "__main__":
    update_slides()
