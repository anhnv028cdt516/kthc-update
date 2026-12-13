# KTHC UPDATE

Repository: `anhnv028cdt516/kthc-update`

## Cấu trúc
- `site/`: website tĩnh hiển thị GitHub Releases.
- `Updater/`: Windows Update Agent .NET 8 WinForms.
- `update.json.example`: manifest mẫu; cần điền URL gói và SHA-256 thật trước khi phát hành.
- `.github/workflows/pages.yml`: workflow triển khai GitHub Pages.

## Build
Trong thư mục `Updater`, chạy:
```powershell
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

## Lưu ý phát hành
Chưa có GitHub Release, gói ZIP cập nhật, `update.json` chính thức hoặc URL bộ cài. Không dùng nút cập nhật cho đến khi phát hành manifest và gói có SHA-256 chính xác. Kiểm thử trên bản sao thư mục KTHC và sao lưu dữ liệu trước khi cập nhật.

## Giao diện
Ứng dụng desktop có ba tab: Cập nhật phần mềm, Bộ cài đặt và Thông tin hỗ trợ. Các liên kết tải bộ cài và cập nhật thông tin đơn vị cần được cung cấp trước khi kích hoạt.