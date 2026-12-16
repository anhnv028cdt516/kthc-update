# KTHC UPDATE RELEASE

Repository: `anhnv028cdt516/kthc-update`

## Chức năng trong ứng dụng Windows
- Cập nhật phần mềm KTHC qua manifest `update.json`, tải đa luồng và xác minh SHA-256.
- Tải bộ cài 24.2/24.1 bằng cách mở trực tiếp liên kết asset trên GitHub Releases; không kiểm tra SHA-256 ở chức năng tải bộ cài.
- Công cụ tạo nhiều đơn vị: chọn tệp `.key`, tệp `.mdb`, chương trình KTHC; tạo `.bat` và shortcut Desktop với `logo.ico` nếu có.
- Hiển thị trạng thái Smart App Control và mở trang cài đặt Windows Security. Ứng dụng không tự tắt/bỏ qua Smart App Control.
- Tự kiểm tra và cập nhật chính KTHC UPDATE từ GitHub Release riêng.

## Phát hành bộ cài KTHC 24.2 và 24.1
Tạo hai GitHub Release riêng:
- Tag `installer-v24.2`, tải lên đúng tệp cài đặt 24.2.
- Tag `installer-v24.1`, tải lên đúng tệp cài đặt 24.1.

Các mã SHA-256 đã cung cấp được lưu để đối chiếu hồ sơ phát hành (không dùng làm điều kiện chặn nút tải trong ứng dụng):
- 24.2: `acd9d7f6f48e3da61fab19b0805bde602d23f9749e9a8a83e8b492ed8b7300aa`
- 24.1: `2f22669fe72913f6dfcbf9953c4252b9292cd6ae5d65a49d09f0f368438cd3b0`

Nếu tệp không khớp hash, ứng dụng xóa tệp tải và không cho dùng.

## Phát hành phiên bản KTHC UPDATE mới
1. Tạo GitHub Release với tag dạng `agent-v24.3` (số phiên bản phải cao hơn bản đang cài).
2. Workflow `.github/workflows/agent-release.yml` tự biên dịch `Updater` cho Windows x64, self-contained, single-file.
3. Workflow đính kèm `KTHCUpdateAgent.exe` vào Release. GitHub cung cấp digest SHA-256; ứng dụng chỉ thay thế khi digest khớp.

Không tải EXE từ nguồn ngoài repository và không tắt Smart App Control để ép chạy. Nên ký số Authenticode cho EXE khi triển khai rộng.

## Công cụ tạo nhiều đơn vị
- Chọn `.key` nguồn (mặc định mở `C:\Caditsys\ten`).
- Chọn `KTHCCLK_24.mdb`.
- Chỉ tự dò và sử dụng đúng `KTHCnet.exe` trong `Program Files` và `Program Files (x86)`; nếu có nhiều ứng viên, kiểm tra lại đường dẫn trước khi tạo.
- Tạo BAT để sao chép key vào `C:\Caditsys` với tên `Tkh.key`, ghi đường dẫn MDB vào `CaseDuLieu_24.txt`, sau đó mở `KTHCnet.exe`.
- Tạo shortcut Desktop cùng tên BAT, lấy `logo.ico` trong thư mục chương trình nếu có.

## Biên dịch thủ công
Trong thư mục `Updater`:
```powershell
dotnet publish .\KthcUpdater.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Lưu ý an toàn
- Trước khi tạo BAT hoặc chạy KTHC, kiểm tra lại tệp KEY và MDB đúng đơn vị.
- Công cụ không sửa nội dung MDB; BAT chỉ ghi đường dẫn MDB vào cấu hình.
- Smart App Control là bảo vệ của Windows; ứng dụng chỉ hiển thị trạng thái và mở trang Windows Security.


### Tên chương trình KTHC chính xác
Công cụ tạo nhiều đơn vị chỉ nhận diện và sử dụng `KTHCnet.exe`. Không sử dụng `KTHC.exe`.


## Liên kết tải bộ cài trong ứng dụng Windows
- KTHC 24.2: https://github.com/anhnv028cdt516/kthc-update/releases/download/installer-v24.2/PhanMemKTHC_24.2.exe
- KTHC 24.1: https://github.com/anhnv028cdt516/kthc-update/releases/download/installer-v24.1/PhanMemKTHC_24.1.exe

Các nút tải nằm ở hàng riêng bên trái mỗi thẻ để không bị khuất trên cửa sổ nhỏ. Công cụ tạo nhiều đơn vị có nút MỞ CÔNG CỤ TẠO BAT. Khi bấm TẠO, chương trình xác nhận KEY, MDB, KTHCnet.exe, hỏi vị trí lưu BAT, kiểm tra tệp đã ghi rồi mới tạo shortcut Desktop.


## Công cụ tạo tối đa 3 đơn vị
Trong tab **Bộ cài đặt**, mở **Công cụ tạo nhiều đơn vị**:
- Chọn một tệp `KTHCnet.exe` dùng chung.
- Mỗi đơn vị chọn riêng một tệp `.key`, một cơ sở dữ liệu `.mdb` và đường dẫn/tên `.bat`.
- Có thể tạo 1, 2 hoặc 3 đơn vị trong một lượt; bỏ trống hoàn toàn một khung để không tạo đơn vị đó.
- Tên KEY đích được cố định mặc định là `C:\Caditsys\Tkh.key`; người dùng không cần nhập.
- Mỗi BAT tạo một shortcut riêng trên Desktop, ưu tiên biểu tượng `logo.ico` cạnh `KTHCnet.exe`.

**Lưu ý vận hành:** Theo mẫu BAT hiện có, các BAT cùng sử dụng `C:\Caditsys\Tkh.key` và `C:\Caditsys\CaseDuLieu_24.txt`. Vì vậy cần chạy từng đơn vị, không mở đồng thời nhiều đơn vị bằng các shortcut này.


## Công cụ tạo tối đa 5 đơn vị
- Tự dò `KTHCnet.exe` trong thư mục cài đặt 32-bit/64-bit; ưu tiên `PhanMemKTHC_24.2`.
- Chọn chương trình dùng chung một lần.
- Nhấn `+ THÊM ĐƠN VỊ` để thêm tối đa 5 nhóm KEY, MDB và BAT độc lập.
- Nút `TẠO BAT` nằm ở đầu cửa sổ.


## Shortcut chạy với quyền Administrator
Các shortcut `.lnk` được tạo cho từng đơn vị được đặt cờ `SLDF_RUNAS_USER` (0x2000), tương đương bật `Properties > Shortcut > Advanced > Run as administrator`. Khi mở shortcut, Windows vẫn hiển thị UAC nếu cấu hình bảo mật yêu cầu xác nhận.


## Tải bộ cài trong ứng dụng
Nút tải 24.1/24.2 mở hộp thoại Save As để người dùng chọn thư mục lưu, sau đó tải trực tiếp từ GitHub bằng HttpClient/DownloadPackageFastAsync. Không gọi Process.Start(URL), không mở trình duyệt hay tab mới.


## Tiến trình tải bộ cài 24.1 và 24.2
Mỗi thẻ tải hiển thị thanh tiến trình và phần trăm 1–100%, kèm dung lượng đã tải/tổng dung lượng. Tiến trình được cập nhật trong ứng dụng, không mở trình duyệt; trạng thái chuyển sang Tải hoàn tất khi tải xong.


## Tiến trình tải dạng hình tròn
Tiến trình tải bộ cài 24.1 và 24.2 được hiển thị bằng vòng tròn 1–100%, đặt gọn ở mép phải của từng thẻ phiên bản. Trạng thái và dung lượng tải hiển thị ở vùng giữa nút tải và vòng tròn.


## Tải bộ cài và chọn thư mục lưu
Trong tab Bộ cài đặt, mỗi phiên bản 24.1/24.2 có vòng tròn tiến trình riêng đặt bên phải. Khi nhấn TẢI BỘ CÀI, ứng dụng mở hộp thoại chọn thư mục (mặc định là Downloads), tải trực tiếp vào thư mục đã chọn, hiển thị phần trăm 1–100% và bật nút MỞ THƯ MỤC TẢI sau khi hoàn tất.


## Bản sửa hiển thị vòng tròn tải
Vòng tròn được thêm trực tiếp vào thẻ phiên bản, luôn hiển thị cả khi chưa tải (vòng nền xanh nhạt), nằm sát mép phải; bố cục được tính lại khi cửa sổ thay đổi kích thước. Khi tải, cung xanh chạy theo phần trăm thực tế và chuyển xanh lá ở 100%. Nút chọn thư mục tải và nút mở thư mục sau khi tải hoàn tất được giữ lại.


## Tối ưu tải bộ cài 24.1 và 24.2
- Ưu tiên HTTP/2, tự hạ cấp nếu CDN không hỗ trợ; tái sử dụng kết nối.
- Thăm dò HTTP Range trước khi tải phân đoạn.
- Tự chọn 3–6 luồng theo dung lượng gói, giới hạn kết nối để tránh nghẽn.
- Buffer đọc/ghi 2 MB, thao tác bất đồng bộ.
- Tiến trình vòng tròn cập nhật theo byte thực nhận, không đợi hết phân đoạn.
- Retry riêng từng phân đoạn; nếu Range không hoạt động thì chuyển sang tải tuần tự.
- Chỉ ghép tệp khi các phân đoạn đủ dung lượng; tự dọn tệp .part tạm.


## Cập nhật giao diện hộp thoại tải và Smart App Control

- Hộp thoại tải 24.1/24.2 dùng Save As thay cho FolderBrowserDialog.
- Tên tệp EXE chính thức được điền sẵn; người dùng chỉ cần chọn thư mục lưu và bấm Save.
- Chương trình luôn lưu theo tên chuẩn `PhanMemKTHC_24.1.exe` hoặc `PhanMemKTHC_24.2.exe`.
- Cửa sổ chính mặc định dùng tỷ lệ gần 3:4, kích thước 790 x 1050 px (có thể phóng to/thu nhỏ); banner giữ đúng tỷ lệ ảnh và các vùng nội dung căn giữa, tự co theo chiều rộng.
- Tab Thông tin hỗ trợ hiển thị đường dẫn Smart App Control trên Windows 11 và nút mở Windows Security. Ứng dụng không tự tắt/bỏ qua Smart App Control.


## Nhận diện thương hiệu HN11

- Logo ứng dụng được thay bằng logo HN11 do người dùng cung cấp.
- Tên cửa sổ và dòng nhận diện đầu trang đổi thành “VĂN PHÒNG HÀ NỘI 11”.
- Logo PNG được nhúng trực tiếp trong assembly để tương thích khi publish single-file.
- Biểu tượng EXE dùng `Updater/app.ico`.


## Nhận diện Văn phòng Hà Nội 11
- Logo `Vphn11.png` do người dùng cung cấp được nhúng vào ứng dụng.
- Biểu tượng EXE/cửa sổ dùng `Updater/app.ico`, tạo từ biểu trưng HN11.
- Tên cửa sổ và tên đơn vị hiển thị: `VĂN PHÒNG HÀ NỘI 11`.

## Tool Kho bạc – TKT Offline 2.0.18
- Nguồn: GitHub Release `Tool_ofline_TKT-KBNN`.
- Tệp: `TKT.Setup.2.0.18.exe`.
- Tải trực tiếp trong ứng dụng, chọn thư mục lưu và hiển thị vòng tròn tiến trình.
- Sau khi tải, kiểm tra SHA-256:
  `6aab75e4dc7965ccac4028f92f94cac173f4c7918c3dd565145f955b9b66c7aa`.
- Nếu mã băm không trùng, tệp tải về bị xóa và không báo thành công.


## Giao diện HN11

- Banner đầu ứng dụng dùng ảnh `Updater/BannerHN11.png` do Văn phòng Hà Nội 11 cung cấp.
- Ảnh được nhúng trực tiếp vào EXE qua `EmbeddedResource`, nên khi publish single-file không cần chép ảnh rời.
- Chiều cao banner tự căn giữa và giữ đúng tỷ lệ khi thay đổi kích thước cửa sổ.


## Giao diện HN11 – thiết kế đồng bộ 3 màn hình
- Màn hình cập nhật, Bộ cài đặt và công cụ, Thông tin hỗ trợ được làm lại theo bộ ảnh thiết kế 3:4 do người dùng cung cấp.
- Hai nút thao tác ở thẻ tiến trình dùng nút bo góc: CẬP NHẬT NGAY màu đỏ và CẬP NHẬT ỨNG DỤNG màu xanh.
- Các thẻ bộ cài, Tool KBNN có vòng tròn tiến trình riêng; các mục hỗ trợ được trình bày thành thẻ có biểu tượng và liên kết.
- Khi mở Bộ cài đặt hoặc Thông tin hỗ trợ, màn hình cập nhật chính được thu lại; nút trở về hiển thị cùng chiều rộng với thanh mục lục.
- Dung lượng 24.2, 24.1 và Tool KBNN được đọc trực tiếp từ trường `assets[].size` của GitHub Releases khi ứng dụng khởi động; không dùng số MB nhập cố định trong mã nguồn.

## Bộ cài Windows x86/x64 (tự chứa .NET 8)

Workflow `agent-release.yml` biên dịch hai bản:
- `win-x64`: Windows 10/11 64-bit.
- `win-x86`: Windows 10 32-bit. Windows 11 không có phiên bản 32-bit.

Cả hai bản đều dùng `--self-contained true` và `PublishSingleFile=true`, nên .NET 8 Runtime và thư viện .NET cần thiết được đóng gói cùng EXE. Bộ cài `KTHC_UPDATE_Setup.exe` chứa cả hai bản và tự chọn đúng kiến trúc khi cài; người dùng không phải tự chọn x86/x64.

### Thiết lập GitHub một lần
Trong kho mã nguồn `kthc-update`, tạo secret Actions có tên `RELEASES_TOKEN`. Token fine-grained cần quyền `Contents: Read and write` chỉ trên kho `kthc-update-releases`. Không ghi token vào mã nguồn hoặc EXE.

### Phát hành
Đẩy tag phiên bản, ví dụ `agent-v24.3.0`, lên kho mã nguồn. GitHub Actions sẽ:
1. Biên dịch bản x64 và x86.
2. Tạo bộ cài chung `KTHC_UPDATE_Setup.exe`.
3. Tạo `SHA256SUMS.txt`.
4. Đưa các tệp vào GitHub Release của kho công khai `kthc-update-releases`.

### Lưu ý tương thích
- Hỗ trợ mục tiêu Windows 10/11; Windows 10 32-bit chỉ chạy bản x86.
- Windows 11 chỉ hỗ trợ 64-bit.
- Bản self-contained không cần cài .NET Runtime riêng, nhưng vẫn cần các thành phần hệ điều hành Windows và cập nhật bảo mật phù hợp.
- Đây là bộ cài cho chính ứng dụng KTHC UPDATE; không bao gồm bộ cài phần mềm KTHC 24.1/24.2 hoặc các chương trình bên ngoài mà ứng dụng cung cấp liên kết tải.
- Cần chạy thử trên máy Windows 10 x86, Windows 10 x64 và Windows 11 x64 trước khi phát hành chính thức.
