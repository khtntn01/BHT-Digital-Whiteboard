# Hướng dẫn cài đặt BHT Digital Whiteboard (Windows 10 / 11)

## 1. Yêu cầu hệ thống
- **Hệ điều hành**: Windows 10 (phiên bản 19041 trở lên) hoặc Windows 11 (64-bit).
- **RAM**: Tối thiểu 4 GB (khuyến nghị 8 GB khi mở tài liệu PDF nhiều trang).
- **Dung lượng ổ cứng**: ~250 MB trống.
- **Thiết bị nhập**: Chuột, màn hình cảm ứng, bảng vẽ Wacom / Surface Pen / bút cảm ứng chuẩn Windows Ink.

## 2. Cài đặt bằng file Setup EXE
1. Tải hoặc chạy tệp cài đặt:
   `BHT_Digital_Whiteboard_Setup.exe`
2. Chọn thư mục cài đặt (mặc định: `%LocalAppData%\Programs\BHT Digital Whiteboard` — không yêu cầu quyền Administrator).
3. Tích chọn các tùy chọn:
   - Tạo lối tắt trên **Desktop**
   - Tạo lối tắt trong **Start Menu**
   - Liên kết định dạng dự án **`.bhtwb`** (nhấp đúp file bài giảng sẽ tự mở bằng BHT Digital Whiteboard)
4. Nhấn **Cài đặt ngay** và đợi tiến trình giải nén hoàn tất.
5. Bộ **Dữ liệu mẫu** (`samples/`) được cài đặt tự động kèm theo ứng dụng để giáo viên trải nghiệm ngay.

## 3. Phiên bản Portable (Chạy ngay không cần cài đặt)
- Mở thư mục `dist\BHT_Digital_Whiteboard_Portable\` (hoặc giải nén `dist\BHT_Digital_Whiteboard_Portable.zip`) và nhấp đúp chạy trực tiếp tệp **`BHTDigitalWhiteboard.exe`** mà không cần cài đặt hay quyền quản trị.

## 4. Gỡ cài đặt
- Mở **Windows Settings → Apps → Installed apps**, tìm **BHT Digital Whiteboard** và chọn **Uninstall**, hoặc chạy lối tắt **Gỡ cài đặt BHT Whiteboard** trong Start Menu.
