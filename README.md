# KTHC UPDATE

Repository: `anhnv028cdt516/kthc-update`

## Thành phần
- `site/`: Trang web tải bộ cài và gói cập nhật từ GitHub Releases.
- `update.json`: Manifest riêng cho gói cập nhật KTHC; không phải bộ cài lần đầu.
- `Updater/`: Mã nguồn Windows Update Agent .NET 8 (cần được đưa từ thư mục Updater trong gói mã nguồn tích hợp lên nhánh main).

## Phát hành bộ cài KTHC
Tạo Release riêng cho từng phiên bản:
- Tag `installer-v24.2`, đính kèm bộ cài 24.2.
- Tag `installer-v24.1`, đính kèm bộ cài 24.1.

SHA-256 ứng dụng Windows kiểm tra:
- 24.2: `acd9d7f6f48e3da61fab19b0805bde602d23f9749e9a8a83e8b492ed8b7300aa`
- 24.1: `2f22669fe72913f6dfcbf9953c4252b9292cd6ae5d65a49d09f0f368438cd3b0`

Tệp chỉ được giữ lại khi hash thực tế khớp. Các mã SHA-256 không thay thế cho đường dẫn/tệp tải lên.

## Tự phát hành KTHC UPDATE
Sau khi thư mục `Updater/` từ gói mã nguồn mới đã được đưa lên repository:
1. Tạo Release với tag dạng `agent-v24.3` (số phiên bản cao hơn bản đang cài).
2. Workflow `.github/workflows/agent-release.yml` tự biên dịch EXE Windows x64, self-contained, single-file.
3. Workflow đính kèm `KTHCUpdateAgent.exe` vào Release.
4. Ứng dụng kiểm tra digest SHA-256 của GitHub trước khi thay thế chính nó.

## Công cụ tạo nhiều đơn vị
Trong ứng dụng Windows: chọn tệp `.key` ở `C:\Caditsys\ten`, chọn cơ sở dữ liệu `.mdb`, xác nhận đường dẫn `KTHC.exe` hoặc `KTHCnet.exe`; tạo BAT và shortcut Desktop với `logo.ico` nếu có.

## Smart App Control
Ứng dụng chỉ đọc trạng thái và mở Windows Security. Không tự tắt hoặc vượt qua Smart App Control. Nên ký số Authenticode cho EXE khi triển khai rộng.

## Build thủ công
Trong thư mục `Updater`:
```powershell
dotnet publish .\KthcUpdater.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```
