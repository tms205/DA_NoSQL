from pathlib import Path
from docx import Document
from docx.shared import Cm, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "output" / "BaoCao_DoAn_VietFilm_NoSQL_CSharp.docx"

def set_font(run, name="Times New Roman", size=13, bold=None, color="000000"):
    run.font.name = name
    run._element.get_or_add_rPr().rFonts.set(qn("w:ascii"), name)
    run._element.get_or_add_rPr().rFonts.set(qn("w:hAnsi"), name)
    run.font.size = Pt(size)
    if bold is not None:
        run.bold = bold
    run.font.color.rgb = RGBColor.from_string(color)

def set_cell_shading(cell, fill):
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = tc_pr.find(qn("w:shd"))
    if shd is None:
        shd = OxmlElement("w:shd")
        tc_pr.append(shd)
    shd.set(qn("w:fill"), fill)

def set_cell_margins(cell, top=110, start=120, bottom=110, end=120):
    tc = cell._tc
    tcPr = tc.get_or_add_tcPr()
    tcMar = tcPr.first_child_found_in("w:tcMar")
    if tcMar is None:
        tcMar = OxmlElement("w:tcMar")
        tcPr.append(tcMar)
    for margin, value in (("top", top), ("start", start), ("bottom", bottom), ("end", end)):
        node = tcMar.find(qn(f"w:{margin}"))
        if node is None:
            node = OxmlElement(f"w:{margin}")
            tcMar.append(node)
        node.set(qn("w:w"), str(value))
        node.set(qn("w:type"), "dxa")

def set_repeat_table_header(row):
    tr_pr = row._tr.get_or_add_trPr()
    tbl_header = OxmlElement("w:tblHeader")
    tbl_header.set(qn("w:val"), "true")
    tr_pr.append(tbl_header)

def add_page_number(paragraph):
    paragraph.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = paragraph.add_run()
    fld_char1 = OxmlElement("w:fldChar")
    fld_char1.set(qn("w:fldCharType"), "begin")
    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    instr.text = " PAGE "
    fld_char2 = OxmlElement("w:fldChar")
    fld_char2.set(qn("w:fldCharType"), "end")
    run._r.extend([fld_char1, instr, fld_char2])
    set_font(run, size=11)

def add_table(doc, headers, rows, widths=None):
    table = doc.add_table(rows=1, cols=len(headers))
    table.autofit = False
    table.style = "Table Grid"
    hdr = table.rows[0]
    set_repeat_table_header(hdr)
    for i, text in enumerate(headers):
        cell = hdr.cells[i]
        cell.text = str(text)
        set_cell_shading(cell, "1F3A5F")
        cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
        set_cell_margins(cell)
        for run in cell.paragraphs[0].runs:
            set_font(run, size=10.5, bold=True, color="FFFFFF")
        if widths:
            cell.width = Cm(widths[i])
    for r_index, row_data in enumerate(rows):
        cells = table.add_row().cells
        for i, text in enumerate(row_data):
            cells[i].text = str(text)
            cells[i].vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
            set_cell_margins(cells[i])
            if r_index % 2:
                set_cell_shading(cells[i], "F2F5F9")
            for paragraph in cells[i].paragraphs:
                paragraph.paragraph_format.space_after = Pt(0)
                paragraph.paragraph_format.line_spacing = 1.05
                for run in paragraph.runs:
                    set_font(run, size=10.5)
            if widths:
                cells[i].width = Cm(widths[i])
    doc.add_paragraph().paragraph_format.space_after = Pt(0)
    return table

def add_body(doc, text, bold_lead=None):
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
    p.paragraph_format.first_line_indent = Cm(1)
    p.paragraph_format.space_after = Pt(7)
    p.paragraph_format.line_spacing = 1.5
    if bold_lead:
        lead = p.add_run(bold_lead)
        set_font(lead, bold=True)
    run = p.add_run(text)
    set_font(run)
    return p

def add_bullets(doc, items):
    for item in items:
        p = doc.add_paragraph(style="List Bullet")
        p.paragraph_format.left_indent = Cm(1)
        p.paragraph_format.space_after = Pt(5)
        p.paragraph_format.line_spacing = 1.4
        set_font(p.add_run(item))

def add_topic_page(doc, number, title, paragraphs, bullets=None, table=None, code=None):
    p = doc.add_paragraph()
    p.style = doc.styles["Heading 1"]
    run = p.add_run(f"{number} {title}")
    set_font(run, size=17, bold=True)
    for text in paragraphs:
        add_body(doc, text)
    if bullets:
        add_bullets(doc, bullets)
    if table:
        add_table(doc, table[0], table[1], table[2] if len(table) > 2 else None)
    if code:
        p = doc.add_paragraph()
        p.paragraph_format.left_indent = Cm(0.6)
        p.paragraph_format.space_before = Pt(6)
        p.paragraph_format.space_after = Pt(6)
        p.paragraph_format.line_spacing = 1.0
        set_font(p.add_run(code), name="Consolas", size=9.5)
    doc.add_page_break()

def build():
    doc = Document()
    section = doc.sections[0]
    section.page_width = Cm(21)
    section.page_height = Cm(29.7)
    section.top_margin = Cm(2.2)
    section.bottom_margin = Cm(2)
    section.left_margin = Cm(3)
    section.right_margin = Cm(2)
    section.header_distance = Cm(1)
    section.footer_distance = Cm(1)

    normal = doc.styles["Normal"]
    normal.font.name = "Times New Roman"
    normal._element.rPr.rFonts.set(qn("w:ascii"), "Times New Roman")
    normal._element.rPr.rFonts.set(qn("w:hAnsi"), "Times New Roman")
    normal.font.size = Pt(13)
    for style_name, size in (("Title", 20), ("Heading 1", 17), ("Heading 2", 15)):
        style = doc.styles[style_name]
        style.font.name = "Times New Roman"
        style._element.rPr.rFonts.set(qn("w:ascii"), "Times New Roman")
        style._element.rPr.rFonts.set(qn("w:hAnsi"), "Times New Roman")
        style.font.size = Pt(size)
        style.font.bold = True
        style.font.color.rgb = RGBColor(0, 0, 0)
        if style_name == "Title":
            p_pr = style.element.get_or_add_pPr()
            border = p_pr.find(qn("w:pBdr"))
            if border is not None:
                p_pr.remove(border)

    header = section.header.paragraphs[0]
    header.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    set_font(header.add_run("ĐỒ ÁN DỮ LIỆU NOSQL  |  VIETFILM"), size=9, color="666666")
    add_page_number(section.footer.paragraphs[0])

    # Cover page
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_font(p.add_run("TRƯỜNG ĐẠI HỌC CÔNG THƯƠNG TP HỒ CHÍ MINH"), size=14, bold=True)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_font(p.add_run("KHOA CÔNG NGHỆ THÔNG TIN"), size=14, bold=True)
    doc.add_paragraph("\n\n")
    p = doc.add_paragraph(style="Title")
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_font(p.add_run("BÁO CÁO ĐỒ ÁN DỮ LIỆU NOSQL"), size=21, bold=True)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_font(p.add_run("XÂY DỰNG WEBSITE GIỚI THIỆU VÀ ĐÁNH GIÁ PHIM TRUYỆN VIỆT NAM"), size=18, bold=True)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_font(p.add_run("MongoDB  Redis  Cassandra  Neo4j"), size=14, bold=True, color="9B1C31")
    doc.add_paragraph("\n")
    add_table(doc, ["Thông tin", "Nội dung"], [
        ["Học phần", "Dữ liệu NoSQL"], ["Giảng viên", "Nguyễn Thị Định"],
        ["Nhóm thực hiện", "Nhóm sinh viên"], ["Sinh viên 1", "____________________________"],
        ["Sinh viên 2", "____________________________"], ["Sinh viên 3", "____________________________"]
    ], [4.2, 10.8])
    p = doc.add_paragraph("\n")
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_font(p.add_run("TP HỒ CHÍ MINH  2026"), size=13, bold=True)
    doc.add_page_break()

    add_topic_page(doc, "", "Lời mở đầu", [
        "Báo cáo trình bày quá trình thiết kế lại website giới thiệu phim truyện Việt Nam theo hướng hoàn toàn NoSQL. Hệ thống kế thừa phạm vi nghiệp vụ của đồ án công nghệ phần mềm trước đây, gồm tra cứu phim, danh sách yêu thích, đánh giá, quản trị nội dung và thống kê. Phần cơ sở dữ liệu quan hệ được thay bằng bốn hệ quản trị có vai trò tách biệt.",
        "Nhóm chọn MongoDB làm nguồn dữ liệu nghiệp vụ chính; Redis lưu cache, leaderboard và dữ liệu có thời hạn; Cassandra tiếp nhận nhật ký phát sinh theo thời gian; Neo4j biểu diễn quan hệ và tạo gợi ý. Báo cáo giải thích các quyết định thiết kế, mô tả mã nguồn, đưa ra truy vấn minh họa và xây dựng kế hoạch kiểm thử có thể lặp lại."
    ], ["Phạm vi không bao gồm phát trực tuyến nội dung phim có bản quyền.", "Dữ liệu mẫu chỉ phục vụ học tập và minh họa kỹ thuật.", "Thông tin thành viên trên trang bìa cần được hoàn thiện trước khi nộp."])

    add_topic_page(doc, "", "Tóm tắt kết quả", [
        "Sản phẩm là một ứng dụng web viết bằng C# 12 trên .NET 8, dùng ASP.NET Core MVC và Razor Views để tạo giao diện phía máy chủ. Người dùng có thể tìm kiếm, lọc phim, xem thông tin chi tiết, lưu yêu thích, gửi đánh giá và nhận gợi ý. Quản trị viên có trang riêng để theo dõi số liệu, quản lý phim, kiểm duyệt đánh giá và khóa hoặc mở tài khoản.",
        "Mã nguồn đi kèm Docker Compose, dữ liệu mẫu, schema của từng cơ sở dữ liệu, truy vấn cơ bản và nâng cao, script sao lưu và phục hồi, tài liệu SRS, SDS cùng kiểm thử. Bộ kiểm thử xUnit kiểm tra xử lý chuỗi, tạo slug và quy tắc xác thực đầu vào. Kiến trúc này đáp ứng hướng xây dựng ứng dụng mới dùng hoàn toàn NoSQL và xử lý bốn loại dữ liệu khác nhau."
    ], table=(["Thành phần", "Kết quả"], [["Ứng dụng", "Website người dùng và trang quản trị"],["CSDL", "MongoDB, Redis, Cassandra, Neo4j"],["Vận hành", "Docker Compose, seed, backup, restore"],["Tài liệu", "SRS, SDS, kiểm thử, demo, hoạt động nhóm"]], [4, 11]))

    toc_rows = [
        ["Chương 1", "Khảo sát hiện trạng và xác định bài toán"], ["Chương 2", "Nền tảng lý thuyết và lựa chọn công nghệ"],
        ["Chương 3", "Phân tích và đặc tả yêu cầu"], ["Chương 4", "Thiết kế dữ liệu và hệ thống"],
        ["Chương 5", "Cài đặt ứng dụng"], ["Chương 6", "Kiểm thử, vận hành và kết luận"],
        ["Phụ lục", "Truy vấn, hướng dẫn demo và tài liệu tham khảo"]
    ]
    add_topic_page(doc, "", "Mục lục nội dung", ["Báo cáo được tổ chức theo quá trình phát triển từ bài toán đến triển khai. Mỗi chương gắn với một nhóm sản phẩm cụ thể trong thư mục mã nguồn."], table=(["Phần", "Nội dung"], toc_rows, [3.2, 11.8]))

    add_topic_page(doc, "", "Danh mục thuật ngữ", ["Các thuật ngữ dưới đây được dùng nhất quán trong báo cáo. Tên sản phẩm và tên công nghệ được giữ nguyên để đối chiếu với mã nguồn và tài liệu chính thức."], table=(["Thuật ngữ", "Giải thích"], [
        ["NoSQL", "Nhóm hệ quản trị không dựa chủ yếu trên mô hình bảng quan hệ"], ["Document", "Tài liệu JSON hoặc BSON có cấu trúc linh hoạt"],
        ["Key value", "Mô hình lưu giá trị theo khóa duy nhất"], ["Wide column", "Mô hình tối ưu ghi và đọc theo partition key"],
        ["Graph", "Mô hình node và relationship cho dữ liệu kết nối"], ["TTL", "Thời gian tồn tại trước khi khóa tự hết hạn"],
        ["SRS", "Đặc tả yêu cầu phần mềm"], ["SDS", "Đặc tả thiết kế phần mềm"]
    ], [3.5, 11.5]))

    raw_topics = r'''[
        ("1.1", "Bối cảnh đề tài", ["Thông tin về phim truyện Việt Nam hiện nằm ở nhiều nguồn khác nhau như báo điện tử, mạng xã hội và trang bán vé. Người xem phải ghép nối thông tin về nội dung, diễn viên, trailer và nhận xét cộng đồng. Một website chuyên biệt giúp quá trình tra cứu có cấu trúc và tạo không gian đánh giá tập trung.", "Đồ án cũ đã giải quyết phần giao diện và nghiệp vụ bằng ASP.NET MVC cùng SQL Server. Phiên bản mới giữ mục tiêu phục vụ khán giả Việt Nam nhưng thiết kế lại toàn bộ tầng dữ liệu. Thay đổi này cho phép minh họa rõ bốn mô hình NoSQL trong cùng một bài toán có nhu cầu đọc nội dung, cache nhanh, ghi log liên tục và phân tích quan hệ."], ["Thông tin phim tập trung và có bộ lọc rõ ràng.", "Nội dung cộng đồng phải qua kiểm duyệt.", "Dữ liệu dẫn xuất không làm tăng tải cho kho nghiệp vụ chính."]),
        ("1.2", "Hiện trạng hệ thống cũ", ["Hệ thống cũ dùng các bảng thể loại, phim, khách hàng, quản trị, yêu thích và đánh giá. Mô hình quan hệ bảo đảm khóa ngoại nhưng buộc các thuộc tính diễn viên, nội dung mở rộng và tương tác phải tách thành nhiều bảng hoặc thay đổi schema khi yêu cầu tăng.", "Chức năng đã có gồm đăng ký, đăng nhập, xem danh sách, tìm kiếm, chi tiết phim, yêu thích, đánh giá và trang quản trị. Đây là nền nghiệp vụ tốt để tái sử dụng. Điểm cần thiết kế lại nằm ở cách phân vùng dữ liệu, truy vấn gợi ý, lưu lịch sử lớn và cache. Phiên bản NoSQL không chuyển đổi từng bảng một cách máy móc mà chọn mô hình theo đường truy cập thực tế."], table=(["Nội dung", "Hệ cũ", "Thiết kế mới"], [["Phim", "Bảng và khóa ngoại", "Document có mảng thể loại và diễn viên"],["Yêu thích", "Bảng nối", "Mảng tham chiếu và quan hệ graph"],["Lịch sử", "Chưa tách", "Cassandra theo người và thời gian"],["Gợi ý", "Thống kê SQL", "Đường đi nhiều cấp trong Neo4j"]], [3.2, 5.3, 5.5])),
        ("1.3", "Mục tiêu dự án", ["Mục tiêu chức năng là cung cấp đầy đủ luồng của website phim: tra cứu, tương tác cá nhân, kiểm duyệt và quản trị. Mục tiêu kỹ thuật là dùng hoàn toàn NoSQL làm nền tảng lưu trữ, trong đó mỗi hệ cơ sở dữ liệu có nhiệm vụ rõ ràng và được thể hiện bằng code, schema, truy vấn cùng thao tác demo.", "Sản phẩm phải chạy lặp lại trên máy khác mà không cần cài từng dịch vụ thủ công. Vì vậy toàn bộ môi trường được mô tả bằng Docker Compose. Script seed tạo dữ liệu mẫu theo cách idempotent; có thể chạy lại mà không nhân đôi phim hoặc tài khoản. Các file truy vấn độc lập giúp giảng viên kiểm tra trực tiếp từng hệ quản trị."], ["Dùng tối thiểu bốn loại dữ liệu NoSQL.", "Có CRUD, tìm kiếm, sắp xếp và thống kê.", "Có import, export, backup, restore và kiểm thử."]),
        ("1.4", "Phạm vi nghiệp vụ", ["Phạm vi người dùng gồm xem phim mới và nổi bật, tìm kiếm theo nội dung, đạo diễn hoặc diễn viên, lọc theo thể loại và năm, xem chi tiết, trailer, điểm số và đánh giá. Thành viên có thể lưu yêu thích, quản lý hồ sơ và gửi một đánh giá trên mỗi phim.", "Phạm vi quản trị gồm thống kê tổng quan, CRUD phim, quản lý trạng thái công bố, duyệt hoặc ẩn đánh giá và khóa tài khoản. Hệ thống không lưu video, không thanh toán và không cấp quyền xem phim. Trailer được dẫn tới nguồn bên ngoài; poster và banner được lưu dưới dạng URL để tập trung vào mô hình dữ liệu."] , table=(["Trong phạm vi", "Ngoài phạm vi"], [["Metadata và review phim", "Phát video có bản quyền"],["Gợi ý dựa trên tương tác", "Mua vé hoặc thuê phim"],["Quản trị nội dung", "Mạng xã hội thời gian thực"],["Audit log", "Kho dữ liệu phân tích doanh nghiệp"]], [7, 7])),
        ("1.5", "Đối chiếu yêu cầu học phần", ["Hướng dẫn học phần cho phép xây dựng ứng dụng hoàn toàn NoSQL và yêu cầu xử lý ít nhất bốn loại dữ liệu. Dự án chọn đúng hướng này. MongoDB, Redis, Cassandra và Neo4j đều xuất hiện trong luồng nghiệp vụ, không chỉ được khởi tạo để minh họa.", "Thang điểm dành hai điểm bổ sung cho phần thiết kế và triển khai khi đề tài không nghiên cứu một GUI Tool mới ngoài các hệ đã học. Dự án tập trung phần điểm này bằng chức năng gợi ý, kiểm duyệt, thống kê, cache, nhật ký và vận hành. Tài liệu nộp gồm source code, script từng database, SRS, SDS, kiểm thử, báo cáo, slide và hoạt động nhóm."], table=(["Yêu cầu", "Bằng chứng"], [["Database và dữ liệu mẫu", "Models, DatabaseInitializer, schema"],["Truy vấn cơ bản nâng cao", "thư mục database"],["Kết nối ứng dụng", "Infrastructure và Services"],["Demo quản trị", "Controllers và Views/Admin"],["Backup restore", "scripts PowerShell"]], [6, 8])),
        ("1.6", "Quy trình phát triển", ["Nhóm áp dụng quy trình tăng dần theo các mốc môn học. Tuần 6 chốt SRS và luồng nghiệp vụ; tuần 7 chốt mô hình dữ liệu; các tuần tiếp theo phát triển chức năng theo lát dọc. Mỗi lát dọc gồm route, xử lý dữ liệu, giao diện và kiểm thử thay vì hoàn thành toàn bộ giao diện trước.", "Quy trình tích hợp ưu tiên MongoDB vì đây là nguồn nghiệp vụ. Redis, Cassandra và Neo4j được bổ sung qua service độc lập. Cách tách này giúp xác định lỗi theo từng kho và cho phép ứng dụng tiếp tục phát triển khi một truy vấn chuyên biệt chưa hoàn thiện."], ["Phân tích yêu cầu trước khi viết schema.", "Thiết kế query-first cho Cassandra.", "Kiểm thử logic thuần và render giao diện tự động."]),
        ("2.1", "Khái niệm dữ liệu NoSQL", ["NoSQL bao gồm nhiều mô hình lưu trữ được thiết kế cho cấu trúc và đường truy cập khác nhau. Dự án không xem NoSQL là một loại cơ sở dữ liệu duy nhất. Document phù hợp dữ liệu nội dung có trường lồng nhau; key-value phù hợp dữ liệu ngắn hạn; wide-column phù hợp luồng sự kiện lớn; graph phù hợp quan hệ nhiều cấp.", "Đổi từ SQL Server sang NoSQL làm thay đổi cách bảo đảm ràng buộc. Khóa ngoại không còn là cơ chế chung giữa các kho. Ứng dụng phải kiểm tra dữ liệu ở tầng service, chọn nguồn sự thật và chấp nhận nhất quán cuối cùng cho cache, graph và số liệu dẫn xuất. Đây là quyết định có chủ ý, không phải hạn chế bị bỏ qua."], table=(["Mô hình", "Đặc điểm", "Ứng dụng"], [["Document", "JSON lồng nhau", "Phim và tài khoản"],["Key value", "Đọc theo khóa, TTL", "Session và cache"],["Wide column", "Partition và clustering", "Nhật ký"],["Graph", "Node và quan hệ", "Gợi ý"]], [3, 5, 6])),
        ("2.2", "MongoDB cho dữ liệu nghiệp vụ", ["MongoDB lưu BSON document và hỗ trợ chỉ mục, aggregation cùng truy vấn văn bản. Movie có các mảng genres và cast được đọc cùng nội dung phim. Cách nhúng này giảm số lần ghép khi mở trang chi tiết, là đường đọc phổ biến nhất của website.", "User và Review vẫn là collection riêng vì vòng đời và quyền truy cập khác nhau. Review dùng compound unique index để ngăn một người tạo nhiều đánh giá cho cùng phim. Các số liệu averageRating, reviewCount và viewCount được lưu trên Movie để trang danh sách đọc nhanh; service tính lại sau mỗi thay đổi trạng thái review."], bullets=["Collection chính gồm users, movies và reviews.", "Chỉ mục text bao phủ title, director, cast và summary.", "Slug, email và username có unique index."]),
        ("2.3", "Redis cho dữ liệu truy cập nhanh", ["Redis giữ dữ liệu theo khóa trong bộ nhớ và hỗ trợ string, list, sorted set cùng thời gian hết hạn (TTL). Trang chủ công khai được cache dưới dạng JSON trong năm phút. Xác thực OTP khi đăng ký và quên mật khẩu dùng khóa `otp:*` và `reg-otp:*` với TTL 5 phút; dữ liệu đăng ký tạm và phiên đổi mật khẩu dùng `reg-data:*` và `reset-token:*` với TTL 10 phút.", "Leaderboard dùng sorted set để tăng điểm theo lượt xem và đọc top phim theo thứ tự giảm dần. Lịch sử tìm kiếm dùng list có tối đa mười phần tử và TTL bảy ngày. Khi admin sửa hoặc xóa phim, service xóa khóa cache liên quan để tránh phục vụ nội dung cũ."], table=(["Mẫu khóa", "Cấu trúc", "TTL"], [["cache:home", "JSON string", "5 phút"],["otp:* / reg-otp:*", "String (mã OTP 6 số)", "5 phút"],["reg-data:* / reset-token:*", "JSON / String (phiên an toàn)", "10 phút"],["recent-searches:*", "List", "7 ngày"],["leaderboard:movies", "Sorted set", "Không bắt buộc"]], [4.5, 6, 3.5])),
        ("2.4", "Cassandra cho nhật ký thời gian", ["Cassandra phân phối dữ liệu theo partition key và sắp xếp bản ghi trong partition bằng clustering key. Thiết kế bắt đầu từ câu hỏi cần trả lời, không bắt đầu từ một bảng chuẩn hóa. Hệ thống cần xem hoạt động của một người trong ngày, sự kiện theo loại trong tháng và lượt xem của một phim trong ngày.", "Ba bảng chứa dữ liệu lặp có chủ ý để phục vụ ba truy vấn mà không quét toàn bộ cụm. Ngày hoặc tháng nằm trong partition key để giới hạn kích thước partition. Event time và timeuuid tạo thứ tự ổn định khi nhiều thao tác xảy ra gần nhau. Báo cáo không dùng ALLOW FILTERING vì lựa chọn đó che giấu partition sai."], bullets=["Ghi sự kiện theo kiểu append.", "Tách bảng theo đường truy vấn.", "Giữ log khi movie nghiệp vụ đã bị xóa."]),
        ("2.5", "Neo4j cho dữ liệu quan hệ", ["Neo4j lưu node và relationship, phù hợp câu hỏi cần đi qua nhiều quan hệ. Dự án tạo các node User, Movie, Genre và Person. Quan hệ bao gồm LIKES, VIEWED, RATED, IN_GENRE, ACTED_IN và DIRECTED.", "Thuật toán gợi ý hiện dùng tín hiệu dễ giải thích: từ người dùng đi tới phim đã tương tác, qua thể loại chung tới phim ứng viên, sau đó loại phim đã thích hoặc đánh giá. Điểm xếp hạng tăng theo số phim đã xem có chung thể loại. Thiết kế có thể mở rộng bằng người dùng tương tự hoặc trọng số thời gian mà không phải thay đổi document nghiệp vụ."], code="MATCH (u:User {id:$userId})-[:LIKES|RATED|VIEWED]->\n      (seen:Movie)-[:IN_GENRE]->(g)<-[:IN_GENRE]-(candidate:Movie)\nWHERE NOT (u)-[:LIKES|RATED]->(candidate)\nRETURN candidate.id, count(DISTINCT seen) AS score\nORDER BY score DESC LIMIT 6"),
        ("2.6", "So sánh bốn hệ quản trị", ["Bốn hệ quản trị không thay thế lẫn nhau trong kiến trúc này. MongoDB có truy vấn linh hoạt nhất cho nghiệp vụ nhưng không tối ưu bằng Redis cho TTL và leaderboard. Cassandra ghi sự kiện theo thời gian tốt hơn document tăng vô hạn. Neo4j diễn đạt truy vấn quan hệ rõ hơn nhiều bước lookup.", "Đổi lại, polyglot persistence làm tăng chi phí vận hành và yêu cầu theo dõi nhất quán. Dự án giảm rủi ro bằng cách chọn MongoDB làm nguồn sự thật. Redis có thể bị xóa và tạo lại; Neo4j có thể đồng bộ từ movie và tương tác; Cassandra là log độc lập. Ranh giới này giúp nhóm giải thích cách phục hồi khi một kho gặp lỗi."], table=(["Tiêu chí", "MongoDB", "Redis", "Cassandra", "Neo4j"], [["Dữ liệu chính", "Tốt", "Không", "Không", "Không"],["TTL cache", "Có", "Rất tốt", "Có", "Không"],["Log lớn", "Khá", "Không", "Rất tốt", "Không"],["Quan hệ nhiều cấp", "Khó", "Không", "Không", "Rất tốt"]], [3.5, 2.6, 2.6, 2.6, 2.6])),
        ("2.7", "Lựa chọn công nghệ ứng dụng", ["C# 12 và .NET 8 được chọn vì phù hợp kiến thức người học, có hệ sinh thái driver ổn định cho cả bốn cơ sở dữ liệu và hỗ trợ dependency injection sẵn có. ASP.NET Core MVC tổ chức controller, service và Razor Views rõ ràng, giảm độ phức tạp so với tách frontend SPA.", "MongoDB.Driver ánh xạ BSON; StackExchange.Redis kết nối Redis; CassandraCSharpDriver thực hiện truy vấn tham số; Neo4j.Driver quản lý phiên graph. ASP.NET Core cung cấp Cookie Authentication, Data Protection, antiforgery và HSTS. BCrypt.Net-Next băm mật khẩu với cost 12."], table=(["Lớp", "Công nghệ"], [["Runtime", "C# 12 và .NET 8"],["Web", "ASP.NET Core MVC và Razor Views"],["MongoDB", "MongoDB.Driver"],["Bảo mật", "Cookie Auth, Data Protection, antiforgery"],["Triển khai", "Docker Compose"]], [4, 10])),
        ("3.1", "Tác nhân và quyền hạn", ["Hệ thống có ba tác nhân trực tiếp. Khách truy cập nội dung công khai nhưng không được tạo tương tác. Thành viên đã đăng nhập có quyền với hồ sơ, yêu thích và đánh giá của chính mình. Quản trị viên có quyền quản lý nội dung và tài khoản nhưng vẫn đi qua cơ chế phân quyền ở máy chủ.", "Phân quyền không dựa vào việc ẩn liên kết trên giao diện. AdminController áp dụng `[Authorize(Roles = \"admin\")]`; các thao tác yêu thích, đánh giá và hồ sơ áp dụng `[Authorize]`. Khi người chưa đăng nhập truy cập chức năng cá nhân, middleware chuyển sang trang đăng nhập."], table=(["Tác nhân", "Đọc", "Ghi"], [["Khách", "Phim và review đã duyệt", "Không"],["Thành viên", "Nội dung và hồ sơ", "Yêu thích, review, hồ sơ"],["Admin", "Toàn bộ dữ liệu quản trị", "Movie, moderation, trạng thái user"]], [3.5, 5.5, 5])),
        ("3.2", "Use case xác thực", ["Đăng ký tài khoản áp dụng quy trình 2 bước: người dùng điền thông tin, hệ thống lưu tạm dữ liệu vào Redis và gửi mã OTP 6 số qua Email (TTL 5 phút). Khi xác thực OTP chính xác, document User mới được tạo trong MongoDB và đăng nhập tự động. Điều này loại bỏ hoàn toàn tài khoản rác.", "Đăng nhập xác thực bằng username hoặc email, so khớp BCrypt cost 12. Thành viên có chức năng đổi mật khẩu tại trang cá nhân. Quên mật khẩu được thiết kế 3 bước chuẩn bảo mật: nhập email nhận OTP thật, xác thực OTP để nhận token an toàn trong Redis (10 phút), sau đó mới chuyển sang form đặt lại mật khẩu mới."], bullets=["Xác thực OTP 2 bước cho đăng ký và 3 bước cho quên mật khẩu.", "Cookie có HttpOnly, SameSite Lax, sliding expiration và thời hạn bảy ngày.", "Mọi POST tự động kiểm tra antiforgery token."]),
        ("3.3", "Use case tra cứu phim", ["Trang kho phim nhận các tham số q, genre, year, sort và page. Service chỉ cho phép các trường lọc đã định nghĩa, luôn thêm điều kiện published=true và giới hạn 12 phần tử mỗi trang. q được chuyển thành biểu thức chính quy đã escape; sắp xếp chỉ chọn một trong mới nhất, điểm cao hoặc lượt xem.", "Kết quả trả về danh sách, tổng số bản ghi, danh mục thể loại và thông tin phân trang. Từ khóa của thành viên được ghi vào Redis list để minh họa dữ liệu truy cập gần đây. Trường hợp không có kết quả được thể hiện rõ thay vì trả một trang trống."], code="db.Movies.Find(filter)\n  .Sort(ordering)\n  .Skip((page - 1) * limit)\n  .Limit(limit)"),
        ("3.4", "Use case xem chi tiết", ["Khi người dùng mở slug, server đọc movie công khai và review đã duyệt. Trang hiển thị poster, banner, tóm tắt, năm, thời lượng, thể loại, đạo diễn, diễn viên, trailer, điểm trung bình và số lượt xem.", "Sau khi xác định movie tồn tại, hệ thống tăng viewCount ở MongoDB, tăng score trong Redis, ghi hai dạng log Cassandra và tạo quan hệ VIEWED trong Neo4j nếu có user. Các thao tác phụ được thực hiện độc lập để một lỗi ghi thống kê không làm mất nội dung mà người dùng đang xem. Thiết kế production nên đưa các thao tác retry vào hàng đợi; bản đồ án giữ service trực tiếp để dễ demo."], table=(["Bước", "Kho dữ liệu", "Mục đích"], [["1", "MongoDB", "Đọc nội dung và review"],["2", "Redis", "Tăng leaderboard"],["3", "Cassandra", "Ghi log theo thời gian"],["4", "Neo4j", "Tạo tín hiệu gợi ý"]], [2, 4, 8])),
        ("3.5", "Use case yêu thích", ["Nút yêu thích yêu cầu đăng nhập. Server tải user, kiểm tra movieId đã có trong mảng favoriteMovieIds hay chưa và thực hiện toggle. `addToSet` bảo đảm không thêm trùng, còn `pull` loại đúng id cần bỏ.", "Cùng lúc đó, Neo4j tạo hoặc xóa quan hệ LIKES giữa User và Movie. MongoDB quyết định trạng thái hiển thị vì là nguồn nghiệp vụ. Graph dùng tín hiệu này để gợi ý. Nếu graph cần phục hồi, quan hệ yêu thích có thể được dựng lại từ mảng của user."], bullets=["Một phim chỉ xuất hiện một lần trong danh sách của mỗi người.", "Người dùng xem lại danh sách ở trang tài khoản.", "Thao tác trả thông báo trạng thái rõ ràng."]),
        ("3.6", "Use case đánh giá", ["Form đánh giá cho phép chọn 1 đến 5 sao, nhập tiêu đề và nội dung. Server kiểm tra rating là số nguyên trong khoảng cho phép, làm sạch chuỗi và yêu cầu nội dung ít nhất ba ký tự. Dữ liệu được upsert theo cặp movieId và userId.", "Mọi đánh giá mới hoặc sửa lại đều trở về pending để admin xem xét. Điều này ngăn người dùng sửa một đánh giá đã duyệt thành nội dung vi phạm mà vẫn hiển thị ngay. Khi gửi, hệ thống ghi activity và quan hệ RATED nhưng chưa thay đổi điểm công khai cho đến khi đánh giá được duyệt."], table=(["Trạng thái", "Hiển thị", "Tính điểm"], [["pending", "Chỉ admin", "Không"],["approved", "Công khai", "Có"],["hidden", "Chỉ admin", "Không"]], [4, 5, 5])),
        ("3.7", "Use case quản trị phim", ["Admin có thể tạo, xem, sửa và xóa movie. Form hỗ trợ chọn tệp tải ảnh poster và banner trực tiếp từ máy tính (tự động lưu vào wwwroot/media/ và hiển thị xem trước trực tiếp), hoặc nhập đường dẫn/URL ảnh linh hoạt. Slug được tạo từ tên phim tiếng Việt và bổ sung timestamp khi trùng. Data Annotations cùng kiểm tra trong controller xác thực dữ liệu trước khi lưu.", "Sau khi ghi MongoDB, service đồng bộ node Movie, Genre, Person và các quan hệ trong Neo4j. Sửa phim xóa cache liên quan. Xóa phim dọn review MongoDB, node graph và cache; log Cassandra được giữ để phục vụ kiểm toán. Form dùng xác nhận trước thao tác xóa."], bullets=["Hỗ trợ tải trực tiếp tệp ảnh poster và banner từ máy tính hoặc nhập URL.", "Diễn viên và thể loại nhập dạng danh sách phân cách bằng dấu phẩy.", "Mọi thao tác tạo và sửa được ghi activity."]),
        ("3.8", "Use case kiểm duyệt", ["Trang kiểm duyệt hiển thị người viết, phim, điểm, nội dung và trạng thái. Admin có thể chuyển review sang approved hoặc hidden. Server ghi người duyệt và thời điểm duyệt để bảo toàn dấu vết nghiệp vụ.", "Sau mỗi thay đổi trạng thái, aggregation chỉ lấy review approved, tính trung bình và số lượng rồi cập nhật movie. Nếu không còn review công khai, điểm và số lượng trở về 0. Cache phim bị xóa sau khi số liệu thay đổi."], code="Review.aggregate([\n  {$match:{movieId,status:'approved'}},\n  {$group:{_id:'$movieId',average:{$avg:'$rating'},count:{$sum:1}}}\n])"),
        ("3.9", "Use case quản lý người dùng", ["Admin xem tài khoản thành viên với họ tên, username, email, ngày đăng ký và trạng thái. Thao tác khóa chuyển trạng thái active thành locked; thao tác lần nữa mở khóa. Tài khoản admin không xuất hiện trong danh sách này để tránh khóa nhầm người quản trị cuối cùng.", "Khóa tài khoản không xóa nội dung. Review đã duyệt vẫn được giữ vì là một phần lịch sử cộng đồng; user chỉ không thể tạo phiên đăng nhập mới. Trong hệ thống production, các session đang hoạt động của user bị khóa cũng nên bị thu hồi theo userId."], bullets=["Không xóa cứng tài khoản từ giao diện.", "Trạng thái được kiểm tra trong luồng đăng nhập.", "Quyền admin không được sửa từ form người dùng."]),
        ("3.10", "Use case thống kê", ["Dashboard admin tổng hợp số movie, thành viên, review và review chờ duyệt. Aggregation theo genres tạo dữ liệu cho biểu đồ thanh. Danh sách phim có viewCount cao nhất giúp admin nhận biết nội dung được quan tâm.", "Số liệu nghiệp vụ trong dashboard đọc từ MongoDB để có kết quả ổn định. Redis leaderboard phù hợp bảng xếp hạng thời gian thực và được trình diễn riêng trên CLI. Cassandra phục vụ phân tích log theo thời gian. Việc tách nguồn giúp giải thích sự khác nhau giữa số liệu đã xác nhận và chỉ số truy cập nhanh."], table=(["Chỉ số", "Nguồn"], [["Tổng phim và user", "MongoDB count"],["Đánh giá chờ duyệt", "MongoDB filter"],["Phân bố thể loại", "MongoDB aggregate"],["Top lượt xem nhanh", "Redis sorted set"],["Sự kiện theo tháng", "Cassandra"]], [7, 7])),
        ("3.11", "Yêu cầu phi chức năng", ["Giao diện dùng dark mode phù hợp nội dung phim, lưới co giãn và các breakpoint 900 cùng 620 pixel. Poster có tỷ lệ 2:3, ảnh dùng lazy loading. Form có nhãn, trạng thái lỗi và thông báo sau thao tác.", "Bảo mật gồm băm mật khẩu, kiểm tra quyền server-side, antiforgery token, cookie HttpOnly, Data Protection, giới hạn request 10 MB cho avatar, whitelist loại quan hệ Cypher và làm sạch dữ liệu text. Hiệu năng được kiểm soát bằng phân trang, chỉ mục, cache TTL và dữ liệu dẫn xuất. Health endpoint hỗ trợ theo dõi tiến trình ứng dụng."], table=(["Nhóm", "Tiêu chí"], [["Hiệu năng", "Tối đa 12 phim mỗi trang; cache TTL"],["Bảo mật", "BCrypt, antiforgery, cookie mã hóa, OTP Email"],["Khả dụng", "Responsive 360 px trở lên, YouTube Theater Mode"],["Bảo trì", "Tách model, controller, service, view"],["Triển khai", "Một lệnh Docker Compose"]], [4, 10])),
        ("4.1", "Kiến trúc tổng thể", ["Trình duyệt gửi yêu cầu tới ứng dụng ASP.NET Core MVC. Controller xác thực đầu vào và quyền, sau đó gọi service nghiệp vụ. Model C# ánh xạ BSON; MovieService, CacheService, ActivityService, GraphService và EmailService che giấu chi tiết của các tầng dữ liệu.", "MongoDB là nguồn sự thật cho tài khoản, movie và review. Redis, Cassandra và Neo4j có dữ liệu phục vụ đường đọc hoặc phân tích riêng. Kiến trúc không dùng distributed transaction. Ghi nghiệp vụ chính hoàn tất trước; dữ liệu dẫn xuất có thể đồng bộ lại. Đây là nhất quán cuối cùng có kiểm soát."], table=(["Lớp", "Thành phần", "Trách nhiệm"], [["Presentation", "Razor Views và CSS", "HTML responsive, Theater Mode"],["Controller", "ASP.NET Core MVC", "HTTP, validate và quyền"],["Service", "Movie, Cache, Activity, Graph, Email", "Nghiệp vụ liên kho và SMTP"],["Data", "4 hệ NoSQL", "Lưu trữ theo mô hình"]], [3, 5, 6])),
        ("4.2", "Mô hình collection users", ["User document chứa thông tin xác thực và hồ sơ cơ bản. `passwordHash` lưu mật khẩu băm an toàn bằng BCrypt (cost 12). Ảnh đại diện `avatarUrl` hỗ trợ tải lên trực tiếp từ thư mục máy tính (lưu vào `/uploads/avatars/` với live preview) hoặc link URL. Username và email được chuẩn hóa chữ thường, có unique index. Role chỉ nhận user hoặc admin; status chỉ nhận active hoặc locked.", "Mảng favoriteMovieIds chứa ObjectId tham chiếu movie. Chọn nhúng mảng tham chiếu vì danh sách thường được đọc cùng hồ sơ và thao tác toggle đơn giản. Nếu số lượng yêu thích tăng rất lớn, có thể tách thành collection riêng theo userId; phạm vi website học tập không cần độ phức tạp đó."], code="{ username, email, passwordHash, fullName, avatarUrl,\n  role: 'user' | 'admin', status: 'active' | 'locked',\n  favoriteMovieIds: [ObjectId], createdAt, updatedAt }"),
        ("4.3", "Mô hình collection movies", ["Movie document gom dữ liệu cần cho trang danh sách và chi tiết. genres là mảng chuỗi; cast là mảng subdocument có name, role và photoUrl. Các trường averageRating, reviewCount và viewCount là số liệu tổng hợp để tránh aggregation mỗi lần dựng lưới.", "Chỉ mục text bao phủ title, director, cast và summary. Chỉ mục ghép phục vụ trạng thái công bố, năm, loại và thể loại. Slug là unique index dùng trong URL. Data Annotations giới hạn năm, thời lượng và loại phim ở form quản trị."], code="{ title, slug, summary, releaseYear, runtimeMinutes, type,\n  genres: [String], director, cast: [{name, role, photoUrl}],\n  posterUrl, bannerUrl, trailerUrl, published,\n  averageRating, reviewCount, viewCount }"),
        ("4.4", "Mô hình collection reviews", ["Review tách khỏi movie vì số lượng tương tác có thể tăng và cần truy vấn quản trị độc lập. movieId và userId có index; compound unique index thực thi quy tắc một review mỗi người mỗi phim ở mức database.", "Trạng thái kiểm duyệt là enum pending, approved hoặc hidden. moderatedBy và moderatedAt ghi dấu admin xử lý. Ứng dụng cập nhật createdAt và updatedAt để sắp xếp. Khi xóa phim, AdminController dọn review bằng DeleteManyAsync vì MongoDB không có cascade foreign key."], table=(["Trường", "Kiểu", "Ràng buộc"], [["movieId", "ObjectId", "Bắt buộc và index"],["userId", "ObjectId", "Bắt buộc và index"],["rating", "Number", "1 đến 5"],["content", "String", "3 đến 2000 ký tự"],["status", "String", "Enum và index"]], [4, 4, 6])),
        ("4.5", "Thiết kế khóa Redis", ["Tên khóa dùng tiền tố theo chức năng để dễ quan sát và xóa chọn lọc. Session cache movie nối ObjectId vào tên khóa. OTP đăng ký (`reg-otp:*`) và quên mật khẩu (`otp:*`) có TTL 5 phút; dữ liệu tạm (`reg-data:*`) và token đặt lại mật khẩu (`reset-token:*`) có TTL 10 phút.", "TTL được đặt ngay trong thao tác ghi để không để lại dữ liệu tạm vĩnh viễn. List lịch sử tìm kiếm được cắt sau mỗi LPUSH. Leaderboard dùng ZINCRBY nên thao tác tăng lượt xem có độ phức tạp phù hợp và tránh đọc-sửa-ghi ở ứng dụng."], code="SET reg-otp:user@vietfilm.vn 654321 EX 300\nSET reg-data:user@vietfilm.vn '...' EX 600\nSET otp:demo@vietfilm.vn 582914 EX 300\nSET reset-token:f8a7b9c1d2e3 demo@vietfilm.vn EX 600\nLPUSH recent-searches:user-id 'phim tình cảm'\nZINCRBY leaderboard:movies 1 movie-id"),
        ("4.6", "Thiết kế bảng Cassandra", ["`activity_by_user` dùng `(user_id,event_date)` làm partition key và `(event_time,event_id)` làm clustering. `activity_by_month` dùng `(month,action)` để nhóm một loại sự kiện trong tháng. `views_by_movie` dùng `(movie_id,view_date)` cho lượt xem theo ngày.", "Metadata được lưu JSON text vì nội dung thay đổi theo action và không phải điều kiện truy vấn. Prepared statement truyền tham số, tránh ghép chuỗi dữ liệu vào CQL. Tên keyspace đến từ biến môi trường nhưng do cấu hình vận hành kiểm soát."], table=(["Bảng", "Partition", "Clustering"], [["activity_by_user", "user_id và event_date", "event_time giảm dần, event_id"],["activity_by_month", "month và action", "event_time giảm dần, event_id"],["views_by_movie", "movie_id và view_date", "viewed_at giảm dần, event_id"]], [4, 5, 5])),
        ("4.7", "Thiết kế đồ thị Neo4j", ["Movie dùng ObjectId MongoDB chuyển thành chuỗi làm id duy nhất. User dùng cách tương tự. Genre và Person dùng name làm khóa duy nhất trong phạm vi đồ án. MERGE giúp thao tác đồng bộ chạy lại không tạo node trùng.", "syncMovie tạo Movie, nối mọi Genre, tạo Person đạo diễn và diễn viên. recordPreference chỉ chấp nhận ba tên quan hệ trong whitelist trước khi đưa vào câu Cypher, vì tên relationship không thể truyền như tham số giá trị. Các giá trị id và thuộc tính vẫn được truyền bằng parameter."], table=(["Node đầu", "Quan hệ", "Node cuối"], [["User", "LIKES", "Movie"],["User", "VIEWED", "Movie"],["User", "RATED", "Movie"],["Movie", "IN_GENRE", "Genre"],["Person", "ACTED_IN", "Movie"],["Person", "DIRECTED", "Movie"]], [4, 4, 6])),
        ("4.8", "Chiến lược nhất quán", ["Không có giao dịch ACID bao trùm bốn hệ quản trị. Hệ thống phân loại dữ liệu thành nghiệp vụ chính và dẫn xuất. Tạo hoặc sửa movie phải thành công ở MongoDB trước. Đồng bộ graph và xóa cache diễn ra sau. Nếu bước graph lỗi, seed có thể chạy lại để tái tạo.", "Lượt xem minh họa tính nhất quán cuối cùng rõ nhất. Người dùng nhận trang ngay sau khi MongoDB trả movie; các số đếm và quan hệ được ghi song song. Chênh lệch ngắn hạn giữa viewCount và Redis leaderboard được chấp nhận. Trong triển khai tải lớn, một outbox hoặc message broker sẽ giúp retry đáng tin cậy hơn."], bullets=["MongoDB là nguồn sự thật.", "Redis có thể xóa và làm nóng lại.", "Neo4j có thể đồng bộ lại từ nghiệp vụ.", "Cassandra giữ sự kiện append độc lập."]),
        ("4.9", "Chỉ mục và hiệu năng", ["Chỉ mục chỉ được tạo cho đường truy vấn thực tế. Unique index bảo vệ định danh. Text index phục vụ tìm kiếm. Index trường lọc giúp trang kho phim. Review có index theo movieId, userId và status để phục vụ trang chi tiết và kiểm duyệt.", "Cassandra không bổ sung secondary index vì bảng đã thiết kế theo partition. Neo4j dùng unique constraint cho id hoặc name, đồng thời cung cấp index phục vụ MERGE. Redis không cần index ngoài cấu trúc sorted set. Ứng dụng giới hạn page size để tránh truy vấn không kiểm soát."], table=(["Kho", "Cơ chế"], [["MongoDB", "Unique, text và single-field indexes"],["Redis", "Hash table, list, sorted set"],["Cassandra", "Partition và clustering order"],["Neo4j", "Unique constraints cho node keys"]], [4, 10])),
        ("4.10", "Bảo mật dữ liệu", ["Mật khẩu không được ghi log hoặc trả về view. Biến môi trường chứa chuỗi kết nối và secret; file mẫu dùng giá trị phát triển và README yêu cầu thay trước production. Kestrel giới hạn request body ở 10 MB cho phép tải ảnh đại diện sắc nét và an toàn.", "Dữ liệu text được trim, giới hạn độ dài và loại thẻ HTML trước khi lưu. Razor mã hóa nội dung động theo mặc định. Quyền admin được xác minh bằng Authorize attribute. Các thao tác ghi chỉ dùng POST và tự động kiểm tra antiforgery token. Khóa Data Protection được lưu ngoài image Docker để cookie còn hợp lệ sau khi container khởi động lại."], bullets=["Không dùng MD5 cho mật khẩu.", "Không xây câu Cypher từ dữ liệu tự do.", "Không cho client quyết định role hoặc trạng thái duyệt."]),
        ("5.1", "Cấu trúc mã nguồn", ["Mã nguồn được chia theo trách nhiệm. `Infrastructure` quản lý cấu hình và kết nối. `Models` định nghĩa document BSON. `Services` chứa logic liên kho. `Controllers` nhận HTTP, kiểm tra quyền và chọn Razor View. `Views` cùng `wwwroot` tạo giao diện. `database` chứa script để demo trực tiếp.", "Cách chia này giữ hàm nhỏ và giúp kiểm thử logic thuần không cần khởi động database. Data Annotations xác thực view model; middleware thống nhất xử lý lỗi và các controller bất đồng bộ dùng Task."], table=(["Thư mục", "Nội dung"], [["Models", "User, Movie, Review"],["Services", "Movie, Cache, Activity, Graph, Email, Initializer"],["Controllers", "Home, Movies, Auth, Account, Admin"],["Views", "Razor người dùng và quản trị"],["database", "Query bốn hệ"],["tests", "xUnit cho utility và validation"]], [4, 10])),
        ("5.2", "Khởi tạo kết nối", ["Dependency Injection tạo client dùng chung cho MongoDB, Redis, Cassandra và Neo4j. Docker Compose chỉ khởi động container ứng dụng sau khi bốn dịch vụ dữ liệu đạt health check.", "DatabaseInitializer tạo chỉ mục MongoDB, gọi CassandraContext tạo keyspace và ba bảng bằng IF NOT EXISTS, tạo constraint Neo4j rồi seed dữ liệu. ASP.NET Core tự quản lý vòng đời tiến trình và đóng tài nguyên khi ứng dụng dừng."], code="builder.Services.AddSingleton<MongoContext>();\nbuilder.Services.AddSingleton<IConnectionMultiplexer>(...);\nbuilder.Services.AddSingleton<IDriver>(...);\nbuilder.Services.AddHostedService<DatabaseInitializer>();"),
        ("5.3", "Cài đặt xác thực", ["Đăng ký dùng Data Annotations để thu thập lỗi đầu vào và trả danh sách một lần. Trước khi InsertOneAsync, server kiểm tra username hoặc email đã tồn tại. BCrypt tạo hash với cost 12. Cookie chỉ giữ các claim cần thiết như id, username, fullName và role.", "Đăng nhập lấy user từ MongoDB, so sánh bằng BCrypt.Verify và kiểm tra status. ASP.NET Core Cookie Authentication phát hành ticket được bảo vệ bằng Data Protection. Nếu có returnUrl hợp lệ, server đưa người dùng trở lại đúng trang sau khi xác thực."], bullets=["Thông báo không tiết lộ username hay email nào tồn tại trong luồng đăng nhập.", "Đăng xuất hủy cookie xác thực.", "Admin được chuyển tới dashboard sau đăng nhập trực tiếp."]),
        ("5.4", "Cài đặt giao diện người dùng", ["Trang chủ dùng banner phim nổi bật, lưới phim mới và vùng gợi ý. Kho phim có form tìm kiếm và bộ lọc. Thẻ phim giữ tỷ lệ poster ổn định, điểm số hiển thị ở góc và ảnh tải lười. Trang chi tiết tích hợp video trailer chế độ rạp chiếu phim YouTube (Theater Mode) siêu rộng 1560px tỉ lệ chuẩn 16:9 khống chế chiều cao 82vh và nền đen điện ảnh có ánh sáng hắt (ambient glow).", "Trang tài khoản hỗ trợ chọn tệp ảnh đại diện từ máy tính kèm xem trước bằng JavaScript, và form đổi mật khẩu an toàn. Các trang nhập OTP riêng biệt cho đăng ký và quên mật khẩu. CSS dùng biến màu, CSS Grid và hai breakpoint. Không dùng framework giao diện để giảm dependency và giúp nhóm kiểm soát thiết kế."], table=(["Màn hình", "Chức năng chính"], [["Trang chủ", "Nổi bật, mới, gợi ý"],["Kho phim", "Tìm, lọc, sort, phân trang"],["Chi tiết", "Metadata, trailer Theater Mode, review"],["Tài khoản", "Hồ sơ, upload avatar, đổi mật khẩu"]], [4, 10])),
        ("5.5", "Cài đặt giao diện quản trị", ["Dashboard dùng bốn thẻ số liệu, biểu đồ thanh thể loại và bảng xếp hạng lượt xem. Menu quản trị tách khỏi điều hướng người dùng. Danh sách phim trình bày poster nhỏ, năm, thể loại, điểm và trạng thái. Form phim dùng grid hai cột trên màn hình rộng và một cột trên điện thoại.", "Trang review trình bày từng nội dung trong một panel với trạng thái và hai hành động duyệt hoặc ẩn. Trang người dùng dùng bảng, cho phép khóa hoặc mở. Mọi thao tác thay đổi đều dùng POST; thao tác xóa phim có xác nhận phía trình duyệt."], bullets=["Bảng có header rõ và cuộn ngang trên màn hình hẹp.", "Badge dùng màu khác nhau cho approved, pending và hidden.", "Nút quản trị vẫn được bảo vệ ở route server."]),
        ("5.6", "Dữ liệu mẫu và truy vấn", ["`Services/DatabaseInitializer.cs` tạo 1 admin, 16 tài khoản thành viên đa dạng, 18 phim Việt Nam kinh điển (có poster và banner thực tế độ phân giải cao trong wwwroot/media/) và 200 đánh giá cộng đồng rải rác các phim. Mỗi movie được upsert theo slug và đồng bộ graph. Seed có thể chạy nhiều lần mà không nhân đôi dữ liệu.", "Thư mục database chứa câu lệnh riêng cho MongoDB, Redis, Cassandra và Neo4j. Mỗi file có truy vấn cơ bản lẫn nâng cao: lọc và aggregation, TTL cùng leaderboard, truy vấn partition theo ngày/tháng, gợi ý và người dùng tương tự trong graph."], table=(["Tài khoản", "Đăng nhập", "Mục đích"], [["Admin", "admin@vietfilm.vn / Admin@123", "Demo quản trị"],["User", "demo / User@123", "Demo tương tác"]], [4, 6, 4])),
        ("5.7", "Triển khai bằng Docker", ["Docker Compose định nghĩa app, MongoDB 7, Redis 7, Cassandra 5 và Neo4j 5 Community. Bốn database dùng named volume để dữ liệu còn sau khi container dừng. Health check ngăn app khởi động trước khi dịch vụ sẵn sàng.", "Dockerfile dùng hai giai đoạn: SDK .NET 8 để restore và publish, sau đó ASP.NET Runtime để chạy cổng 3000. DatabaseInitializer tự tạo cấu trúc và dữ liệu mẫu khi ứng dụng khởi động. Các cổng database được mở để giảng viên dùng GUI hoặc CLI trên máy host."], code="docker compose up --build\ndocker compose logs -f app\ndotnet test\ndocker compose down"),
        ("6.1", "Chiến lược kiểm thử", ["Kiểm thử chia ba lớp. Unit test xUnit kiểm tra TextHelper và Data Annotations. Build Release phát hiện lỗi biên dịch và Razor. Kiểm thử tích hợp chạy sau khi Docker khởi động để xác minh route công khai, quyền admin, CRUD và dữ liệu xuất hiện đúng kho.", "Kịch bản được viết theo đầu vào, thao tác và kết quả quan sát được. Các bài kiểm tra quyền luôn gồm trường hợp thành công và bị từ chối. Kiểm thử database không chỉ xem giao diện mà còn truy vấn trực tiếp MongoDB, Redis, Cassandra và Neo4j."], table=(["Lớp", "Phạm vi", "Cách chạy"], [["Unit", "TextHelper và validation", "dotnet test"],["Build", "C# và Razor", "dotnet build -c Release"],["Tích hợp", "HTTP và bốn CSDL", "Docker cùng checklist"],["Nghiệm thu", "Luồng người dùng", "Kịch bản demo"]], [3, 7, 4])),
        ("6.2", "Kết quả kiểm thử tự động", ["Bộ test kiểm tra làm sạch HTML, bóc tách danh sách, tạo slug tiếng Việt và các trường hợp hợp lệ hoặc không hợp lệ cho đăng ký, đăng nhập, đổi mật khẩu, quên mật khẩu và xác thực OTP. Các test không phụ thuộc database nên có thể lặp lại ổn định.", "Tại thời điểm đóng gói báo cáo, build Release hoàn thành không có lỗi hoặc cảnh báo; toàn bộ 37 test xUnit đạt 100%. Docker Compose đã khởi động đủ năm container; health endpoint và các trang chính trả HTTP 200, còn khu vực admin chuyển hướng đăng nhập khi chưa xác thực."], table=(["Kiểm tra", "Kết quả"], [["Build Release", "Đạt, 0 lỗi và 0 cảnh báo"],["xUnit", "37 trên 37 đạt (100%)"],["Docker services", "5 container hoạt động"],["HTTP smoke test", "Các trang chính đạt"],["Phân quyền admin", "Chuyển hướng khi chưa đăng nhập"]], [7, 7])),
        ("6.3", "Kiểm thử chức năng", ["Các kịch bản chính gồm đăng nhập admin, từ chối mật khẩu sai, chặn user vào admin, tìm kiếm, lọc, yêu thích, gửi và sửa review, duyệt hoặc ẩn review, CRUD movie, khóa user và health check. Mỗi kịch bản cần chụp màn hình giao diện cùng dữ liệu trong kho liên quan khi hoàn thiện bản nộp.", "Review gửi mới phải ở pending và không hiển thị phía khách. Sau khi admin duyệt, review xuất hiện và điểm phim thay đổi. Khi người dùng yêu thích, MongoDB có ObjectId trong favoriteMovieIds và Neo4j có LIKES. Khi xem phim, Redis tăng score và Cassandra có bản ghi ngày hiện tại."], bullets=["Thử cả luồng đúng và sai.", "Xóa dữ liệu test hoặc chạy seed lại trước demo.", "Ghi ngày, người kiểm thử và kết quả thực tế vào biên bản."]),
        ("6.4", "Sao lưu và phục hồi", ["Script backup tạo archive MongoDB, chép dump Redis và yêu cầu Cassandra tạo snapshot. MongoDB chứa nghiệp vụ chính nên archive của nó là thành phần phục hồi quan trọng nhất. Neo4j có thể được đồng bộ lại bằng seed và dữ liệu tương tác từ MongoDB; triển khai production nên bổ sung neo4j-admin dump theo lịch bảo trì.", "Script restore chép archive vào container MongoDB, chạy mongorestore với `--drop`, xóa file tạm rồi yêu cầu chạy seed để bảo đảm dữ liệu mẫu và graph được đồng bộ. Thư mục backups bị gitignore. Trước phục hồi thực tế cần xác minh đúng file, giữ một bản cũ và thông báo thời gian dừng dịch vụ."], code=".\\scripts\\backup.ps1\n.\\scripts\\restore.ps1 -MongoArchive .\\backups\\mongodb-YYYYMMDD-HHMMSS.archive"),
        ("6.5", "Đánh giá kết quả", ["Dự án đã chuyển phạm vi website phim từ SQL Server sang kiến trúc hoàn toàn NoSQL và giữ các chức năng chính của đồ án cũ. Bốn hệ quản trị đều có vai trò trong luồng chạy. Thiết kế có dữ liệu mẫu, truy vấn minh họa, phân quyền, giao diện responsive và tài liệu vận hành.", "Điểm mạnh là ranh giới dữ liệu rõ, khả năng demo trực tiếp và mã nguồn đủ nhỏ để giải thích. Hạn chế là chưa có hàng đợi retry cho ghi liên kho, chưa tải ảnh lên object storage, chưa có rate limiting và chưa chạy benchmark. Các hạn chế này không cản trở mục tiêu học phần nhưng cần xử lý trước khi triển khai công khai."], table=(["Nội dung", "Đạt được", "Hướng cải tiến"], [["Nhất quán", "Nguồn sự thật rõ", "Outbox và retry queue"],["Media", "Lưu URL", "Object storage và CDN"],["Bảo mật", "Session và BCrypt", "Rate limit và CSRF token"],["Quan sát", "Health và log", "Metrics và tracing"]], [4, 5, 5])),
        ("6.6", "Kết luận", ["VietFilm NoSQL đáp ứng bài toán giới thiệu, đánh giá và quản trị phim Việt Nam bằng một kiến trúc polyglot persistence có thể giải thích và chạy lặp lại. MongoDB xử lý nghiệp vụ; Redis giảm độ trễ cho dữ liệu tạm; Cassandra lưu sự kiện theo thời gian; Neo4j tạo giá trị từ quan hệ.", "Quá trình thiết kế cho thấy chuyển sang NoSQL không phải đổi tên bảng thành collection. Mỗi mô hình cần được chọn từ đường truy vấn và đặc tính vòng đời dữ liệu. Việc xác định nguồn sự thật, dữ liệu dẫn xuất và cách phục hồi quan trọng ngang với schema. Mã nguồn và tài liệu đi kèm tạo nền để nhóm tiếp tục bổ sung ảnh chụp, kết quả kiểm thử tích hợp và thông tin thành viên trước khi nộp."], ["Hoàn thiện thông tin nhóm và ảnh chụp giao diện trên máy Docker.", "Chạy toàn bộ checklist tích hợp và ghi kết quả thực tế.", "Đổi mật khẩu phát triển trước buổi demo trên mạng dùng chung."]),
        ("A.1", "Truy vấn MongoDB minh họa", ["MongoDB được kiểm tra bằng bốn nhóm truy vấn: lọc và sắp xếp, tìm kiếm, aggregation thể loại và lookup review với user cùng movie. File chạy được lưu tại `database/mongodb/queries.mongosh.js`.", "Aggregation thể loại unwind mảng genres, group theo tên và tính tổng phim, điểm trung bình cùng lượt xem. Lookup minh họa khả năng ghép khi cần báo cáo; luồng trang chi tiết dùng MongoDB.Driver để tải review và ánh xạ người dùng."], code="db.movies.aggregate([\n {$match:{published:true}}, {$unwind:'$genres'},\n {$group:{_id:'$genres',totalMovies:{$sum:1},\n          avgRating:{$avg:'$averageRating'},\n          totalViews:{$sum:'$viewCount'}}},\n {$sort:{totalViews:-1}}\n])"),
        ("A.2", "Truy vấn Redis và Cassandra minh họa", ["Redis demo TTL bằng SET EX và TTL, leaderboard bằng ZINCRBY cùng ZREVRANGE, lịch sử bằng LPUSH, LTRIM và EXPIRE. Các lệnh cho thấy ít nhất hai nhóm key-value có vòng đời khác nhau.", "Cassandra demo ba truy vấn luôn cung cấp đầy đủ partition key. Câu lệnh theo user và ngày trả hoạt động mới nhất; theo month và action trả sự kiện cùng loại; theo movie và ngày trả lượt xem. Không có truy vấn quét hoặc ALLOW FILTERING."], code="ZREVRANGE leaderboard:movies 0 9 WITHSCORES\nSELECT * FROM activity_by_user\nWHERE user_id='demo-user-id' AND event_date='2026-09-22'\nLIMIT 50;"),
        ("A.3", "Truy vấn Neo4j minh họa", ["Truy vấn cơ bản tìm phim chung thể loại. Truy vấn nâng cao đi từ User tới Movie đã tương tác, tới Genre rồi sang candidate. Một truy vấn khác đi qua những người cùng thích một phim để đề xuất movie họ thích mà user chưa thích.", "Khi demo, nhóm nên hiển thị graph trước, sau đó chạy Cypher và giải thích từng bước MATCH. Điều quan trọng là chứng minh đường đi nhiều cấp có ý nghĩa nghiệp vụ, không chỉ tạo node và quan hệ."], code="MATCH (u:User {id:$userId})-[:LIKES]->(m:Movie)<-[:LIKES]-(other:User)\n      -[:LIKES]->(recommendation:Movie)\nWHERE NOT (u)-[:LIKES]->(recommendation)\nRETURN recommendation.title, count(DISTINCT other) AS peerScore\nORDER BY peerScore DESC LIMIT 10"),
        ("A.4", "Kịch bản demo theo thang điểm", ["Buổi demo bắt đầu bằng kiến trúc và vai trò bốn database, sau đó mở dữ liệu và truy vấn trực tiếp. Phần ứng dụng đi theo hành trình thành viên: tìm phim, xem chi tiết, yêu thích, gửi review. Cửa sổ admin duyệt review, sửa movie và xem dashboard. Cuối cùng chạy test và backup.", "Mỗi thao tác phải liên kết với tiêu chí chấm. Khi xem phim, chỉ ra bốn ghi nhận ở MongoDB, Redis, Cassandra và Neo4j. Khi duyệt review, chỉ ra trạng thái và điểm được tính lại. Cách trình bày này chứng minh database thực sự phục vụ ứng dụng."], table=(["Thời lượng", "Nội dung"], [["2 phút", "Bài toán và kiến trúc"],["4 phút", "Schema và truy vấn bốn CSDL"],["5 phút", "Luồng user và admin"],["2 phút", "Test, backup, restore"],["2 phút", "Kết quả và câu hỏi"]], [4, 10])),
        ("A.5", "Tài liệu tham khảo", ["Tài liệu kỹ thuật được ưu tiên từ trang chính thức của từng công nghệ. Ngày truy cập cần được cập nhật khi nhóm hoàn thiện bản nộp và kiểm tra phiên bản đang chạy."], table=(["Tài liệu", "Địa chỉ"], [["ASP.NET Core MVC", "https://learn.microsoft.com/aspnet/core/mvc/"],["MongoDB .NET Driver", "https://www.mongodb.com/docs/drivers/csharp/current/"],["Redis Documentation", "https://redis.io/docs/latest/"],["Apache Cassandra Documentation", "https://cassandra.apache.org/doc/latest/"],["Neo4j .NET Driver", "https://neo4j.com/docs/dotnet-manual/current/"],["Docker Compose", "https://docs.docker.com/compose/"]], [5, 9])),
    ]'''
    import ast
    topics = ast.literal_eval(raw_topics.replace("table=", "").replace("bullets=", "").replace("code=", ""))

    for number, title, paragraphs, *extras in topics:
        kwargs = {}
        if extras:
            # Extras are passed positionally in the order bullets, table, code only when tagged below.
            pass
        # Decode common variants by inspecting values from the tuple tail.
        for value in extras:
            if isinstance(value, list):
                kwargs["bullets"] = value
            elif isinstance(value, tuple):
                kwargs["table"] = value
            elif isinstance(value, str):
                kwargs["code"] = value
        add_topic_page(doc, number, title, paragraphs, **kwargs)

    # Remove the final blank page break.
    body = doc._element.body
    if len(body) >= 2:
        last_p = body[-2]
        if last_p.tag == qn("w:p"):
            body.remove(last_p)

    OUT.parent.mkdir(parents=True, exist_ok=True)
    doc.core_properties.title = "Báo cáo đồ án dữ liệu NoSQL VietFilm"
    doc.core_properties.subject = "Website giới thiệu và đánh giá phim truyện Việt Nam"
    doc.core_properties.author = "Nhóm sinh viên"
    doc.save(OUT)
    print(OUT)

if __name__ == "__main__":
    build()
