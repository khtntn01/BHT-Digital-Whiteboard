# Danh sách trạng thái chức năng — BHT Digital Whiteboard

## 1. Hệ thống bảng viết điện tử & Giao diện
- [x] Bảng trắng không giới hạn kích thước (Infinite Canvas), phóng to/thu nhỏ (10%–800%), di chuyển bảng.
- [x] Nhiều trang trong một tài liệu: thêm, xóa, nhân bản, đổi thứ tự, chuyển đổi nhanh; mở nhiều bảng theo tab.
- [x] Lưu & mở dự án `.bhtwb` (nén GZip UTF-8), tự động lưu & khôi phục sau sự cố.
- [x] Bố cục Scrble Ink: **Menu Ngang trên cùng có icon** + **Panel Thuộc Tính Phải bật/ẩn linh hoạt (`◧ Thuộc tính`)** hiển thị theo từng công cụ đang chọn; chế độ Sáng / Tối / Trình chiếu, Toàn màn hình (`F11`).

## 2. Công cụ viết, vẽ & tẩy (Ink Engine)
- [x] Real-Time Stylus (`StylusPlugIn`), nhận diện lực nhấn, độ nghiêng bút, đầu tẩy đảo ngược, chống tì tay (Palm Rejection), hỗ trợ chuột & cảm ứng.
- [x] **3 loại bút vẽ tinh gọn**: `Bút thường` (Regular), `Bút mực` (Fountain), `Bút dạ quang` (Highlighter) + độ dày, độ mờ, bảng màu tùy chỉnh & danh sách bút yêu thích.
- [x] Đầy đủ 4 chế độ tẩy: Tẩy một phần (cắt vector), Tẩy theo nét, Tẩy theo vùng khoanh, Xóa toàn trang.
- [x] Chọn, di chuyển, **8 nút kéo đổi kích thước (4 góc + 4 cạnh)** + nhập Rộng/Cao chính xác, cắt/sao chép/dán, hoàn tác (`Ctrl+Z`) & làm lại (`Ctrl+Y`).

## 3. Công cụ Toán học, Đồ thị, Vật lý & Tài liệu
- [x] **Hình Toán**: 12 đối tượng hình học + nhập kích thước Rộng × Cao + kéo sửa kích thước trực tiếp; 4 dụng cụ ảo (Thước kẻ, Thước đo góc 180°, Compa, Ê-ke) có thanh tỷ lệ kích thước.
- [x] **Vẽ Đồ Thị Hàm Số (`📈 Đồ thị`)**: Bộ phân tích biểu thức `MathExpressionEvaluator` (`+ - * / ^ ()`, `sin`, `cos`, `tan`, `abs`, `sqrt`, `ln`, `log`, `exp`, nhân ngầm định) vẽ đường cong liên tục kèm xử lý tiệm cận trên trục `Oxy`.
- [x] **Vẽ Sơ Đồ Vật Lý (`⚡ Vật lý`)**: 11 mẫu Vật lý THCS (Mạch điện, Pin, Điện trở, Bóng đèn, Ampe kế, Vôn kế, Khóa K, Thấu kính hội tụ/phân kỳ, Lực, Mặt phẳng nghiêng) kèm thanh tỷ lệ `0.5x–2.0x`.
- [x] Chèn PNG, JPG, SVG, PDF nhiều trang (viết chú thích trực tiếp lên PDF), Word `.docx`, Video `.mp4/.wmv/.avi`, kéo thả từ Explorer; Văn bản Unicode & LaTeX (`WpfMath`); Xuất PDF, PNG/JPG, quay `.avi`.

## 4. AI Làm đẹp chữ viết tay & Trợ lý AI Giảng dạy
- [x] **AI Đọc → Chữ đánh máy ngay ngắn theo hàng (`HandwritingToText`)**: Nhận diện theo từng dòng, căn lề thẳng hàng, chọn **Font chữ Windows tùy ý**, cỡ chữ, giãn dòng, Đậm/Nghiêng/Căn lề trong Preview & Panel Phải.
- [x] Vẫn giữ các chế độ làm đẹp vector nét viết tay (Nhẹ, Tiêu chuẩn, Chữ viết bảng, Ngay ngắn), khoanh vùng, tự động làm đẹp & **↩ Hoàn nguyên gốc**.
- [x] **Menu Hỏi AI & Vẽ hình (`AskAiAndDrawAsync`)**: Nhập câu hỏi Toán/Lý/Hóa, giải phương trình bậc 2, tóm tắt bảng, tạo câu hỏi trắc nghiệm, và ra lệnh AI vẽ trực tiếp hình học có kích thước, đồ thị hàm số `y = f(x)`, sơ đồ mạch điện/thấu kính lên bảng.

## 5. Công cụ giáo viên & Đóng gói
- [x] 7 chế độ nền bảng/giấy, Đồng hồ bấm giờ / đếm ngược, Chọn ngẫu nhiên học sinh, Rèm che nội dung, Trình chiếu từng bước.
- [x] Bộ dữ liệu mẫu (`samples/`), Trình cài đặt Windows (`BHT_Digital_Whiteboard_Setup.exe`) & **Bản chạy ngay không cần cài đặt Portable (`BHTDigitalWhiteboard.exe` / `.zip`)**.

## 6. Ghi chú mở rộng
- [ ] Nhận diện chữ viết tay tiếng Việt offline đầy đủ dấu phụ thuộc gói *Vietnamese Handwriting* của Windows 10/11 (nếu thiếu máy vẫn chạy bộ nhận diện offline dự phòng không lỗi).
