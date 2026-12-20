# Hướng dẫn sử dụng BHT Digital Whiteboard (Giao diện Scrble Ink & Thanh Thuộc Tính Phải)

## 1. Bố cục tối đa diện tích bảng (Menu Ngang + Panel Thuộc Tính Phải)
- **Menu Ngang phía trên (Icon trực quan)**:
  - **`☰ Tệp`**: Bảng mới, Mở/Lưu `.bhtwb`, Xuất PDF, Xuất PNG/JPG, Giao diện Sáng/Tối/Trình chiếu.
  - **Bút nhanh (Quick Pens)**: Bút đen, Bút mực xanh, Bút đỏ chấm bài, Dạ quang vàng — chạm 1 lần để viết ngay.
  - **Các nhóm công cụ chính có icon**:
    - `🖊 Bút`: Viết với **3 loại bút chuyên dụng** (Bút thường, Bút mực, Bút dạ quang).
    - `🧽 Tẩy`: Tẩy một phần, Tẩy theo nét, Tẩy theo vùng, Xóa trang.
    - `⬚ Chọn`: Chọn, di chuyển, kéo **8 nút điều chỉnh kích thước**, Cắt/Dán, Đổi màu, Căn chỉnh.
    - `✋ Kéo`: Trượt bảng không giới hạn (`Infinite Canvas`).
    - `📐 Hình Toán`: 12 hình học chuẩn, **nhập Rộng × Cao (px)**, kéo viền đổi kích thước tự do & 4 dụng cụ ảo (Thước, Đo góc, Compa, Ê-ke kèm thanh tỷ lệ kích thước).
    - `📈 Đồ thị`: Vẽ đồ thị hàm số `y = f(x)` trực tiếp trên trục tọa độ `Oxy` (hỗ trợ `x^2`, `sin(x)`, `cos(x)`, `sqrt(x)`, `abs(x)`, `1/x`...).
    - `⚡ Vật lý`: Bộ ký hiệu & sơ đồ Vật lý THCS (Mạch điện hoàn chỉnh, Pin, Điện trở, Bóng đèn, Ampe kế, Vôn kế, Khóa K, Thấu kính hội tụ/phân kỳ, Lực, Mặt phẳng nghiêng) kèm thanh chỉnh tỷ lệ.
    - `🔤 Văn bản`: Hộp văn bản Unicode tiếng Việt, Công thức LaTeX & Ký hiệu Toán–Lý–Hóa.
    - `📎 Chèn ▾`: PDF nhiều trang (viết trực tiếp lên PDF), Ảnh, Word, Video.
    - `✨ AI`: AI Làm đẹp chữ viết tay thành văn bản đánh máy ngay ngắn theo hàng + Khung **Hỏi AI & Yêu cầu vẽ hình / giải toán**.
    - `🏫 Lớp học ▾`: Nền bảng/giấy viết, Đồng hồ, Chọn ngẫu nhiên HS, Rèm che, Trình chiếu từng bước, Chụp ảnh, Quay video `.avi`.
- **Panel Thuộc Tính Bên Phải (`◧ Thuộc tính`)**: Tự động hiển thị đúng bảng tùy chỉnh của công cụ đang chọn trên menu ngang và có thể bấm `◧ Thuộc tính` để **bật/ẩn** linh hoạt.
- **Thanh góc dưới phải**: Chuyển trang nhanh (`◀ / ▶`), Quản lý trang, Thu phóng (`− / + / Vừa`), toàn màn hình (`F11`) và thu gọn toàn bộ thanh (`▲`).

## 2. AI Làm đẹp chữ viết tay → Chữ đánh máy ngay ngắn theo hàng
1. Viết chữ lên bảng hoặc chọn **✨ AI** trên menu ngang (hoặc khoanh vùng chữ).
2. Chọn **Font chữ tùy chọn** (hỗ trợ font Windows tiếng Việt như `Segoe UI`, `Times New Roman`, `Arial`, `Calibri`, `Tahoma`...) và **Cỡ chữ** ngay trên Panel Thuộc Tính Phải hoặc trong cửa sổ Xem trước (`BeautifierPreviewWindow`).
3. Mặc định ở chế độ **AI Đọc → Chữ đánh máy ngay ngắn theo hàng**: AI phân tích từng dòng chữ viết tay và xuất thành các dòng văn bản đánh máy thẳng hàng, căn lề ngay ngắn. Ngoài ra vẫn hỗ trợ làm đẹp giữ nét viết tay (Nhẹ / Tiêu chuẩn / Chữ viết bảng / Ngay ngắn) và **↩ Hoàn nguyên gốc**.

## 3. Hỏi AI & Yêu cầu vẽ hình trên bảng
Trong mục **✨ AI** ở Panel Phải, nhập câu hỏi hoặc yêu cầu vào ô **Hỏi AI / Yêu cầu vẽ hình** rồi nhấn **Gửi AI**:
- Vẽ hình có kích thước: `"Vẽ hình tròn bán kính 90"`, `"Vẽ hình chữ nhật 300x180"`.
- Vẽ đồ thị / sơ đồ Vật lý: `"Vẽ đồ thị y = x^2 - 2x"`, `"Vẽ mạch điện có bóng đèn"`, `"Vẽ thấu kính hội tụ"`.
- Giải phương trình & hỏi kiến thức THCS: `"Giải x^2 - 5x + 6 = 0"`, `"Định luật Ôm"`.
