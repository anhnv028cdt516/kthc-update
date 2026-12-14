# KTHC UPDATE

Repository: `anhnv028cdt516/kthc-update`

## Nội dung
- `site/`: Trang tải bộ cài và gói cập nhật từ GitHub Releases.
- `Updater/`: Windows Update Agent .NET 8 WinForms.
- `update.json`: Manifest của gói cập nhật tự động; không phải bộ cài lần đầu.

## Đưa bộ cài KTHC lên GitHub

1. Chuẩn bị file cài đặt chính thức, đã kiểm thử. Nên đặt tên có phiên bản và kiến trúc, ví dụ:
   - `KTHC_Setup_24.2_x64.exe`
   - `KTHC_Setup_24.2_x86.exe`
   - Hoặc gói ZIP bộ cài nếu quy trình cài đặt yêu cầu.
2. Vào tab **Releases** của repository: https://github.com/anhnv028cdt516/kthc-update/releases
3. Chọn **Draft a new release**.
4. Tạo tag phiên bản, ví dụ `installer-v24.2` (tag riêng với `v24.2` dùng cho gói cập nhật).
5. Đặt tiêu đề `Bộ cài KTHC 24.2`, ghi rõ yêu cầu Windows, kiến trúc 32/64-bit và hướng dẫn cài đặt.
6. Trong **Attach binaries**, kéo thả các file bộ cài x86/x64 đã kiểm thử.
7. Chọn **Publish release**.
8. Quay lại trang GitHub Pages của dự án, mục **Bộ cài đặt KTHC** sẽ tự đọc Release assets và hiện nút tải. Chỉ các tệp đặt tên/nhãn rõ là bộ cài mới được hiển thị trong mục này.

## Gói cập nhật tự động
Giữ Release/tag `v24.2` và `update.json` riêng cho gói cập nhật tự động. Không đặt file bộ cài lần đầu vào `update.json` nếu chưa thay đổi cơ chế cập nhật của ứng dụng.

## Kiểm tra trước khi phát hành
- Kiểm tra gói trên máy ảo Windows x64 và x86 phù hợp.
- Kiểm tra chữ ký số và SHA-256, ghi hash vào ghi chú phát hành.
- Kiểm tra đường dẫn cài đặt, quyền ghi, dữ liệu kế toán và khả năng gỡ/cài lại.
- Không phát hành tệp cài đặt khi chưa xác minh nguồn và nội dung.