using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Net.Http.Json;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;

namespace KthcUpdater;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

public sealed class MainForm : Form
{
    private const string ManifestUrl = "https://raw.githubusercontent.com/anhnv028cdt516/kthc-update/main/update.json";
    private readonly HttpClient http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        // Tối ưu tải gói lớn từ GitHub/CDN: cho phép nhiều kết nối đồng thời,
        // tái sử dụng kết nối và không giải nén HTTP tự động (ZIP đã được nén).
        var handler = new SocketsHttpHandler
        {
            // GitHub Releases thường chuyển hướng sang CDN; giữ kết nối sống
            // và cho phép ghép nhiều yêu cầu Range trên HTTP/2.
            MaxConnectionsPerServer = 8,
            EnableMultipleHttp2Connections = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(15),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(3),
            ConnectTimeout = TimeSpan.FromSeconds(15),
            AutomaticDecompression = DecompressionMethods.None
        };
        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMinutes(45),
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("KTHCUpdateAgent/Vs1.02.4");
        return client;
    }
    private string installPath = "";
    private readonly Label statusValue = new();
    private readonly Label detailValue = new();
    private readonly Label percentValue = new();
    private readonly Label versionValue = new();
    private readonly CircularProgressControl progress = new();
    private readonly CircularProgressControl selfUpdateProgress = new();
    private readonly Label selfUpdateProgressLabel = new();
    private readonly Button updateButton = new();
    private readonly Button selfUpdateButton = new();
    private bool busy;
    private UpdateManifest? selectedRollbackManifest;
    private Action? showUpdateScreen;
    private bool installerAuthenticated;
    private readonly Dictionary<string, Label> downloadStatusLabels = new(StringComparer.OrdinalIgnoreCase);

    private static Image LoadHeaderBanner()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KthcUpdater.BannerHN11.png")
            ?? throw new InvalidOperationException("Không tìm thấy tài nguyên banner BannerHN11.png trong ứng dụng.");
        using var source = Image.FromStream(stream);
        return new Bitmap(source);
    }

    private static float UiScale = 1.00f; // Tỷ lệ được tính một lần theo vùng màn hình Windows khi khởi động.

    private static int U(int value) => Math.Max(1, (int)Math.Round(value * UiScale));
    private static float U(float value) => Math.Max(5.5f, value * UiScale);

    private static void ScaleControlTree(Control parent, float factor, float fontFactor)
    {
        foreach (Control child in parent.Controls)
        {
            if (child.Dock == DockStyle.None)
            {
                child.Location = new Point(
                    (int)Math.Round(child.Left * factor),
                    (int)Math.Round(child.Top * factor));
                child.Size = new Size(
                    Math.Max(1, (int)Math.Round(child.Width * factor)),
                    Math.Max(1, (int)Math.Round(child.Height * factor)));
            }
            if (child.Font != null)
            {
                using var scaledFont = new Font(child.Font.FontFamily,
                    Math.Max(5.5f, child.Font.Size * fontFactor), child.Font.Style, child.Font.Unit);
                child.Font = (Font)scaledFont.Clone();
            }
            child.Margin = new Padding(
                (int)Math.Round(child.Margin.Left * factor),
                (int)Math.Round(child.Margin.Top * factor),
                (int)Math.Round(child.Margin.Right * factor),
                (int)Math.Round(child.Margin.Bottom * factor));
            child.Padding = new Padding(
                (int)Math.Round(child.Padding.Left * factor),
                (int)Math.Round(child.Padding.Top * factor),
                (int)Math.Round(child.Padding.Right * factor),
                (int)Math.Round(child.Padding.Bottom * factor));
            ScaleControlTree(child, factor, fontFactor);
        }
    }

    public MainForm()
    {
        bool scalingLayout = true;
        Text = "KTHC UPDATE - VĂN PHÒNG HÀ NỘI 11 - Vs1.02.4";
        FormClosed += (_, _) => installerAuthenticated = false;
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? System.Drawing.SystemIcons.Application;
        StartPosition = FormStartPosition.CenterScreen;
        // Giữ nguyên kích thước hiển thị trên các màn hình DPI khác nhau.
        // Không để Windows tự phóng to giao diện khi máy tính đặt Scale 125%/150%/200%.
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        // Khung thiết kế gốc 800 x 1257. Kích thước vật lý được tính ở cuối
        // constructor để toàn bộ cửa sổ vừa vùng làm việc, không bị Windows cắt.
        Size = new Size(800, 1257);
        BackColor = Color.FromArgb(244, 247, 251);
        Font = new Font("Segoe UI", 9.5F);
        DoubleBuffered = true;

        // Banner HN11 được nhúng trong EXE. PictureBox chiếm toàn bộ vùng header
        // và dùng Zoom để hiển thị trọn ảnh, giữ nguyên tỷ lệ, không cắt/méo nội dung.
        // Banner đã cắt bỏ khoảng trắng thừa, tỷ lệ gần khớp vùng header để phủ ngang đẹp và rõ chi tiết.
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(4, 48, 112) };
        var banner = new PictureBox
        {
            Dock = DockStyle.Fill,
            Image = LoadHeaderBanner(),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(4, 48, 112),
            Margin = Padding.Empty
        };
        header.Controls.Add(banner);
        // Khu vực nội dung dùng các mục xổ xuống thay cho TabControl.
        // Trang cập nhật luôn hiển thị; Bộ cài đặt và Hỗ trợ mở rộng ngay bên dưới.
        var content = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(244, 247, 251),
            Padding = new Padding(0)
        };

        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Color.FromArgb(244, 247, 251)
        };
        rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(172)));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.Dock = DockStyle.Fill;
        content.Dock = DockStyle.Fill;
        rootLayout.Controls.Add(header, 0, 0);
        rootLayout.Controls.Add(content, 0, 1);
        Controls.Add(rootLayout);

        var intro = new Label
        {
            Text = "Cập nhật phần mềm KTHC",
            Font = new Font("Segoe UI", 22, FontStyle.Bold),
            ForeColor = Color.FromArgb(19, 35, 78),
            Location = new Point(24, 40),
            AutoSize = true
        };
        var introSub = new Label
        {
            Text = "Kiểm tra phiên bản mới, tải gói cập nhật và thay thế các tệp chương trình an toàn.",
            ForeColor = Color.FromArgb(103, 117, 134),
            Font = new Font("Segoe UI", 16),
            Location = new Point(26, 108),
            Size = new Size(680, 42),
            AutoSize = false
        };
        var mainUpdatePanel = new Panel
        {
            Location = new Point(0, 0),
            Size = new Size(740, 562),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.FromArgb(244, 247, 251)
        };
        content.Controls.Add(mainUpdatePanel);
        mainUpdatePanel.Controls.AddRange([intro, introSub]);

        var progressCard = MakeCard(0, 197, 740, 365);
        progressCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        var progressTitle = new Label
        {
            Text = "TIẾN TRÌNH CẬP NHẬT",
            Font = new Font("Segoe UI", 15, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 73, 130),
            Location = new Point(28, 18),
            AutoSize = true
        };
        progress.Location = new Point(28, 108);
        progress.Size = new Size(118, 118);
        progress.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        progress.Value = 0;

        statusValue.Text = "Sẵn sàng kiểm tra cập nhật";
        statusValue.Font = new Font("Segoe UI", 17, FontStyle.Bold);
        statusValue.ForeColor = Color.FromArgb(35, 51, 71);
        statusValue.Location = new Point(172, 98);
        statusValue.Size = new Size(350, 48);
        statusValue.AutoSize = false;
        statusValue.MaximumSize = Size.Empty;
        statusValue.TextAlign = ContentAlignment.MiddleLeft;

        detailValue.Text = "Nhấn Cập nhật ngay để bắt đầu.";
        detailValue.Font = new Font("Segoe UI", 13, FontStyle.Regular);
        detailValue.ForeColor = Color.FromArgb(103, 117, 134);
        detailValue.Location = new Point(174, 158);
        detailValue.Size = new Size(350, 28);
        detailValue.AutoSize = false;
        percentValue.Visible = false;

        versionValue.Text = "Phiên bản mới: chưa kiểm tra";
        versionValue.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        versionValue.ForeColor = Color.FromArgb(103, 117, 134);
        versionValue.Location = new Point(174, 208);
        versionValue.AutoSize = true;
        progressCard.Controls.AddRange([progressTitle, statusValue, detailValue, progress, versionValue]);

        // Vòng tròn tiến trình riêng cho cập nhật chính ứng dụng KTHC UPDATE.
        selfUpdateProgress.Location = new Point(620, 108);
        selfUpdateProgress.Size = new Size(82, 82);
        selfUpdateProgress.Value = 0;
        selfUpdateProgress.AccessibleName = "Tiến trình cập nhật ứng dụng";
        selfUpdateProgressLabel.Text = "CẬP NHẬT ỨNG DỤNG";
        selfUpdateProgressLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        selfUpdateProgressLabel.ForeColor = Color.FromArgb(28, 73, 130);
        selfUpdateProgressLabel.TextAlign = ContentAlignment.MiddleCenter;
        selfUpdateProgressLabel.Location = new Point(560, 194);
        selfUpdateProgressLabel.Size = new Size(170, 34);
        selfUpdateProgressLabel.AutoEllipsis = true;
        progressCard.Controls.AddRange([selfUpdateProgress, selfUpdateProgressLabel]);

        updateButton.Text = "CẬP NHẬT NGAY";
        StyleButton(updateButton, true);
        updateButton.Location = new Point(28, 266);
        updateButton.Size = new Size(335, 64);
        updateButton.Text = "⟳  CẬP NHẬT NGAY";
        updateButton.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        updateButton.BackColor = Color.FromArgb(196, 55, 55);
        updateButton.FlatAppearance.BorderColor = Color.FromArgb(196, 55, 55);
        updateButton.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        MakeRoundedButton(updateButton, 20);
        updateButton.Click += async (_, _) => await RunUpdate();

        selfUpdateButton.Text = "CẬP NHẬT KTHC UPDATE";
        StyleButton(selfUpdateButton, false);
        selfUpdateButton.Location = new Point(378, 266);
        selfUpdateButton.Size = new Size(335, 64);
        selfUpdateButton.Text = "⇩  CẬP NHẬT ỨNG DỤNG";
        selfUpdateButton.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        selfUpdateButton.BackColor = Color.FromArgb(13, 83, 151);
        selfUpdateButton.ForeColor = Color.White;
        selfUpdateButton.FlatAppearance.BorderColor = Color.FromArgb(13, 83, 151);
        selfUpdateButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(20, 112, 190);
        selfUpdateButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(8, 66, 125);
        selfUpdateButton.UseVisualStyleBackColor = false;
        selfUpdateButton.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        MakeRoundedButton(selfUpdateButton, 20);
        selfUpdateButton.Click += async (_, _) => await CheckAndUpdateAgentAsync();

        progressCard.Controls.AddRange([updateButton, selfUpdateButton]);

        // Tự bố trí theo chiều rộng thực tế; không dùng Anchor Right để tránh WinForms
        // tự dịch vị trí lần thứ hai khiến nút bị trôi ra ngoài khung khi cửa sổ đổi kích thước.
        void LayoutProgressCard()
        {
            if (scalingLayout) return;
            int w = progressCard.ClientSize.Width;
            int buttonWidth = Math.Max(U(160), (w - U(56) - U(14)) / 2);
            int buttonHeight = U(64);
            int left = U(28);
            int updateX = left;
            int selfX = left + buttonWidth + U(14);

            updateButton.Location = new Point(updateX, U(266));
            selfUpdateButton.Location = new Point(selfX, U(266));
            updateButton.Size = selfUpdateButton.Size = new Size(buttonWidth, buttonHeight);

            int ringLeft = Math.Max(U(540), w - U(116));
            selfUpdateProgress.Location = new Point(ringLeft, U(108));
            selfUpdateProgress.Size = new Size(U(82), U(82));
            selfUpdateProgressLabel.Location = new Point(Math.Max(U(520), w - U(180)), U(194));
            selfUpdateProgressLabel.Size = new Size(U(166), U(34));

            int textWidth = Math.Max(U(180), ringLeft - statusValue.Left - U(24));
            statusValue.Width = textWidth;
            detailValue.Width = textWidth;
            versionValue.MaximumSize = new Size(textWidth, 0);
        }

        progressCard.Resize += (_, _) => LayoutProgressCard();
        mainUpdatePanel.Resize += (_, _) => LayoutProgressCard();
        mainUpdatePanel.Controls.Add(progressCard);
        LayoutProgressCard();

        // Hai nút xổ xuống dạng thanh mục lục, đồng bộ màu sắc với giao diện HN11.
        var installerToggle = new Button
        {
            Text = "▸  BỘ CÀI ĐẶT VÀ CÔNG CỤ",
            Location = new Point(18, 18),
            Size = new Size(704, 54),
            TextAlign = ContentAlignment.MiddleLeft,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        StyleButton(installerToggle, false);
        MakeRoundedButton(installerToggle, 12);
        installerToggle.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        installerToggle.BackColor = Color.FromArgb(216, 234, 255);
        installerToggle.ForeColor = Color.FromArgb(19, 35, 78);
        installerToggle.FlatAppearance.BorderColor = Color.FromArgb(104, 174, 245);

        var installerPanel = new Panel
        {
            Location = new Point(18, 66),
            Size = new Size(740, 375),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.FromArgb(244, 247, 251),
            Visible = false
        };
        AddDownloadCard(installerPanel, 8, 8, "Phần mềm KTHC phiên bản 24.2", "installer242");
        AddDownloadCard(installerPanel, 8, 126, "Phần mềm KTHC phiên bản 24.1", "installer241");
        AddDownloadCard(installerPanel, 8, 244, "Công cụ tạo nhiều đơn vị", "multiUnit");

        var supportToggle = new Button
        {
            Text = "▸  THÔNG TIN HỖ TRỢ",
            Location = new Point(18, 18),
            Size = new Size(704, 54),
            TextAlign = ContentAlignment.MiddleLeft,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        StyleButton(supportToggle, false);
        MakeRoundedButton(supportToggle, 12);
        supportToggle.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        supportToggle.BackColor = Color.FromArgb(216, 234, 255);
        supportToggle.ForeColor = Color.FromArgb(19, 35, 78);
        supportToggle.FlatAppearance.BorderColor = Color.FromArgb(104, 174, 245);

        var supportPanel = new Panel
        {
            Location = new Point(18, 66),
            Size = new Size(740, 810),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.FromArgb(244, 247, 251),
            Visible = false
        };
        var supportTitle = new Label
        {
            Text = "THÔNG TIN HỖ TRỢ",
            Font = new Font("Segoe UI", 21, FontStyle.Bold),
            ForeColor = Color.FromArgb(35, 51, 71),
            AutoSize = true,
            Location = new Point(18, 8)
        };
        var supportSub = new Label
        {
            Text = "Kênh liên hệ và các đường dẫn phục vụ khách hàng sử dụng phần mềm KTHC.",
            ForeColor = Color.FromArgb(103, 117, 134),
            AutoSize = true,
            Font = new Font("Segoe UI", 11),
            Location = new Point(20, 44)
        };
        supportPanel.Controls.AddRange([supportTitle, supportSub]);
        AddInfoCard(supportPanel, 8, 108, "CẬP NHẬT THÔNG TIN ĐƠN VỊ", "Truy cập liên kết để khách hàng cập nhật thông tin đơn vị.", "Liên kết chưa được cung cấp", null);
        AddInfoCard(supportPanel, 8, 214, "LIÊN HỆ HỖ TRỢ ZALO", "Nguyễn Văn Ánh  •  0969.338.332", "Mở Zalo hỗ trợ", "https://zalo.me/0969338332");
        AddInfoCard(supportPanel, 8, 320, "HƯỚNG DẪN SỬ DỤNG PHẦN MỀM", "Video hướng dẫn sử dụng phần mềm KTHC.", "bit.ly/videovphn11", "https://bit.ly/videovphn11");
        AddDownloadCard(supportPanel, 8, 426, "TẢI TOOL KBNN", "toolKBNN");

        // Thẻ Smart App Control được bố trí cùng hàng như ảnh mẫu:
        // biểu tượng bên trái, mô tả ở giữa và nút Windows Security bên phải.
        var smartCard = MakeCard(8, 535, 724, 142);
        var smartIcon = CreateSupportIcon("windows", 72);
        smartIcon.Location = new Point(16, 34);
        var smartSeparator = new Panel
        {
            BackColor = Color.FromArgb(0, 123, 220),
            Location = new Point(96, 18),
            Size = new Size(3, 106)
        };
        var sacTitle = new Label
        {
            Text = "SMART APP CONTROL – WINDOWS 11",
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            ForeColor = Color.FromArgb(35, 51, 71),
            Location = new Point(120, 14),
            Size = new Size(390, 30),
            AutoEllipsis = true
        };
        var sacStatus = new Label
        {
            Text = GetSmartAppControlStatus(),
            Font = new Font("Segoe UI", 10.5F),
            ForeColor = Color.FromArgb(42, 58, 85),
            Location = new Point(120, 48),
            Size = new Size(390, 26),
            AutoEllipsis = true
        };
        var sacPath = new Label
        {
            Text = "Start > Settings > Privacy & security > Windows Security > Open Windows Security > App & browser control > Smart App Control settings",
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = Color.FromArgb(70, 86, 105),
            Location = new Point(120, 76),
            Size = new Size(390, 54),
            AutoSize = false
        };
        var sacButton = new Button
        {
            Text = "⛨  MỞ WINDOWS SECURITY",
            Location = new Point(530, 43),
            Size = new Size(178, 58)
        };
        StyleButton(sacButton, false);
        sacButton.Click += (_, _) => OpenExternal("ms-settings:windowsdefender");
        smartCard.Controls.AddRange([smartIcon, smartSeparator, sacTitle, sacStatus, sacPath, sacButton]);
        supportPanel.Controls.Add(smartCard);

        // Lịch sử phiên bản: thẻ co giãn theo chiều rộng thực tế của cửa sổ.
        var rollbackCard = MakeCard(8, 690, 724, 128);
        rollbackCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        var rollbackTitle = new Label
        {
            Text = "LỊCH SỬ PHIÊN BẢN VÀ KHÔI PHỤC",
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            ForeColor = Color.FromArgb(19, 35, 78),
            Location = new Point(18, 14),
            Size = new Size(430, 28),
            AutoEllipsis = true
        };
        var rollbackDescription = new Label
        {
            Text = "Xem toàn bộ phiên bản phát hành trên GitHub, chọn bản cần cập nhật hoặc khôi phục.",
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = Color.FromArgb(70, 86, 105),
            Location = new Point(19, 47),
            Size = new Size(680, 34),
            AutoEllipsis = true
        };
        var rollbackButton = new Button
        {
            Text = "↶  XEM LỊCH SỬ VÀ CHỌN PHIÊN BẢN",
            Location = new Point(18, 70),
            Size = new Size(680, 44),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        StyleButton(rollbackButton, true);
        rollbackButton.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        rollbackButton.BackColor = Color.FromArgb(13, 83, 151);
        rollbackButton.ForeColor = Color.White;
        rollbackButton.Click += async (_, _) => await ShowRollbackDialogAsync();
        rollbackCard.Controls.AddRange([rollbackTitle, rollbackDescription, rollbackButton]);
        supportPanel.Controls.Add(rollbackCard);

        var backToUpdateButton = new Button
        {
            Text = "←  CẬP NHẬT PHẦN MỀM KTHC",
            Location = new Point(18, 18),
            Size = new Size(704, 54),
            Visible = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        StyleButton(backToUpdateButton, false);
        MakeRoundedButton(backToUpdateButton, 12);
        backToUpdateButton.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        backToUpdateButton.BackColor = Color.FromArgb(216, 234, 255);
        backToUpdateButton.ForeColor = Color.FromArgb(19, 35, 78);
        backToUpdateButton.FlatAppearance.BorderColor = Color.FromArgb(104, 174, 245);
        content.Controls.AddRange([installerToggle, installerPanel, supportToggle, supportPanel, backToUpdateButton]);

        bool installerExpanded = false;
        bool supportExpanded = false;
        void ArrangeDropdownSections()
        {
            if (scalingLayout) return;

            bool anySectionOpen = installerExpanded || supportExpanded;
            int panelLeft = Math.Max(U(12), (content.ClientSize.Width - mainUpdatePanel.Width) / 2);
            int sectionLeft = panelLeft + U(8);
            int sectionWidth = Math.Max(U(220), mainUpdatePanel.Width - U(16));

            installerToggle.Width = sectionWidth;
            supportToggle.Width = sectionWidth;
            backToUpdateButton.Width = sectionWidth;
            installerToggle.Height = U(72);
            supportToggle.Height = U(72);
            backToUpdateButton.Height = U(72);
            installerPanel.Width = mainUpdatePanel.Width;
            installerPanel.Height = U(375);
            supportPanel.Width = mainUpdatePanel.Width;
            supportPanel.Height = U(840);

            mainUpdatePanel.Visible = !anySectionOpen;
            backToUpdateButton.Visible = anySectionOpen;
            backToUpdateButton.Location = new Point(sectionLeft, U(28));
            installerToggle.Visible = true;
            supportToggle.Visible = true;

            if (!anySectionOpen)
            {
                // Màn hình 1: tiến trình cập nhật ở trên, hai mục chức năng thu gọn phía dưới.
                installerToggle.Location = new Point(sectionLeft, U(595));
                installerPanel.Location = new Point(panelLeft, U(675));
                installerPanel.Visible = false;
                supportToggle.Location = new Point(sectionLeft, U(685));
                supportPanel.Location = new Point(panelLeft, U(765));
                supportPanel.Visible = false;
                content.AutoScrollMinSize = new Size(0, U(770));
            }
            else if (installerExpanded)
            {
                // Màn hình 2: thanh quay lại, bộ cài đặt, ba thẻ tải và thanh hỗ trợ.
                installerToggle.Location = new Point(sectionLeft, U(128));
                installerPanel.Location = new Point(panelLeft, U(210));
                installerPanel.Visible = true;
                supportToggle.Location = new Point(sectionLeft, U(608));
                supportPanel.Location = new Point(panelLeft, U(690));
                supportPanel.Visible = false;
                content.AutoScrollMinSize = new Size(0, U(690));
            }
            else
            {
                // Màn hình 3: thanh quay lại, bộ cài đặt thu gọn và khối hỗ trợ đầy đủ.
                installerToggle.Location = new Point(sectionLeft, U(118));
                installerPanel.Location = new Point(panelLeft, U(200));
                installerPanel.Visible = false;
                supportToggle.Location = new Point(sectionLeft, U(206));
                supportPanel.Location = new Point(panelLeft, U(288));
                supportPanel.Visible = true;
                content.AutoScrollMinSize = new Size(0, supportPanel.Bottom + U(24));
            }

            installerToggle.Text = (installerExpanded ? "▾" : "▸") + "  BỘ CÀI ĐẶT VÀ CÔNG CỤ";
            supportToggle.Text = (supportExpanded ? "▾" : "▸") + "  THÔNG TIN HỖ TRỢ";
        }
        installerToggle.Click += (_, _) =>
        {
            // Chỉ yêu cầu đăng nhập khi mở khu vực Bộ cài đặt và Công cụ.
            // Trạng thái xác thực chỉ tồn tại trong bộ nhớ của phiên chạy hiện tại.
            if (!installerExpanded && !installerAuthenticated)
            {
                using var login = new LoginDialog();
                if (login.ShowDialog(this) != DialogResult.OK)
                    return;

                installerAuthenticated = true;
            }

            installerExpanded = !installerExpanded;
            supportExpanded = false;
            ArrangeDropdownSections();
        };
        supportToggle.Click += (_, _) =>
        {
            supportExpanded = !supportExpanded;
            installerExpanded = false;
            ArrangeDropdownSections();
        };
        backToUpdateButton.Click += (_, _) =>
        {
            installerExpanded = false;
            supportExpanded = false;
            ArrangeDropdownSections();
        };
        // Cho phép các luồng cập nhật/khôi phục ở cấp Form đưa người dùng về màn hình tiến trình.
        showUpdateScreen = () =>
        {
            installerExpanded = false;
            supportExpanded = false;
            ArrangeDropdownSections();
            content.AutoScrollPosition = Point.Empty;
            statusValue.Text = "Sẵn sàng cập nhật phần mềm KTHC";
            detailValue.Text = "Đang chuẩn bị quy trình cập nhật / khôi phục phiên bản đã chọn.";
        };
        void ApplyCompactCenteredLayout()
        {
            if (scalingLayout) return;
            // Co theo vùng hiển thị, không giữ các ngưỡng chiều rộng lớn gây tràn ngang.
            int availableWidth = Math.Max(1, content.ClientSize.Width - 28);
            int cardWidth = Math.Min(availableWidth, U(740));
            int left = Math.Max(U(12), (content.ClientSize.Width - cardWidth) / 2);

            mainUpdatePanel.Location = new Point(left, 0);
            mainUpdatePanel.Width = cardWidth;
            mainUpdatePanel.Height = U(562);
            progressCard.Location = new Point(0, U(197));
            progressCard.Width = cardWidth;

            int dropdownLeft = left + U(8);
            int dropdownWidth = Math.Max(U(220), cardWidth - U(16));
            installerToggle.Location = new Point(dropdownLeft, installerToggle.Top);
            installerToggle.Width = dropdownWidth;
            installerToggle.Height = U(72);
            installerPanel.Location = new Point(left, installerPanel.Top);
            installerPanel.Width = cardWidth;
            supportToggle.Location = new Point(dropdownLeft, supportToggle.Top);
            supportToggle.Width = dropdownWidth;
            supportToggle.Height = U(72);
            supportPanel.Location = new Point(left, supportPanel.Top);
            supportPanel.Width = cardWidth;
            // Thẻ lịch sử phiên bản tự co theo cửa sổ, nút luôn nằm trọn trong thẻ và dễ nhìn.
            int historyWidth = Math.Max(U(220), cardWidth - U(16));
            rollbackCard.Location = new Point(U(8), U(690));
            rollbackCard.Width = historyWidth;
            rollbackCard.Height = U(128);
            rollbackTitle.Location = new Point(U(18), U(12));
            rollbackTitle.Size = new Size(Math.Max(U(180), historyWidth - U(36)), U(28));
            rollbackDescription.Location = new Point(U(18), U(43));
            rollbackDescription.Size = new Size(Math.Max(U(180), historyWidth - U(36)), U(30));
            rollbackButton.Location = new Point(U(18), U(78));
            rollbackButton.Size = new Size(Math.Max(U(180), historyWidth - U(36)), U(40));
            backToUpdateButton.Location = new Point(dropdownLeft, backToUpdateButton.Top);
            backToUpdateButton.Width = dropdownWidth;
            backToUpdateButton.Height = U(72);
        }

        // Tính một tỷ lệ duy nhất từ vùng làm việc của Windows. Giữ canvas gốc 800 x 1257,
        // thu đồng bộ mọi tọa độ và font để không cắt nội dung trên màn hình thấp.
        Rectangle workArea = (Screen.PrimaryScreen ?? Screen.FromControl(this)).WorkingArea;
        float fitScale = Math.Min(1.0f,
            Math.Min((workArea.Width - 24f) / 800f, (workArea.Height - 44f) / 1197f));
        fitScale = Math.Clamp(fitScale, 0.45f, 1.0f);
        using (var dpiGraphics = Graphics.FromHwnd(IntPtr.Zero))
        {
            float dpiScale = Math.Max(1.0f, dpiGraphics.DpiX / 96.0f);
            float fontScale = fitScale / dpiScale;
            ScaleControlTree(content, fitScale, fontScale);
        }
        UiScale = fitScale;
        rootLayout.RowStyles[0].Height = U(172);
        ClientSize = new Size(U(800), U(1197));
        MinimumSize = Size;
        MaximumSize = Size;

        scalingLayout = false;
        content.Resize += (_, _) => ApplyCompactCenteredLayout();
        ApplyCompactCenteredLayout();
        ArrangeDropdownSections();
        _ = RefreshGitHubAssetSizesAsync();
    }

    private static string DetectInstalledPath()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            @"C:\Program Files (x86)",
            @"C:\Program Files"
        }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase);

        var found = new List<string>();
        foreach (var root in roots)
        {
            var candidate = Path.Combine(root, "DTSoft Software Ltd", "PhanMemKTHC_24.2");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "KTHCnet.exe")))
                found.Add(Path.GetFullPath(candidate));
        }
        found = found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (found.Count == 1) return found[0];
        if (found.Count > 1) throw new InvalidOperationException("Phát hiện nhiều thư mục KTHC 24.2. Để tránh cập nhật nhầm dữ liệu, chương trình đã dừng và yêu cầu kiểm tra thủ công.");
        throw new DirectoryNotFoundException("Không tự tìm thấy thư mục KTHC 24.2 trong Program Files. Chương trình sẽ xác định vị trí mới theo kiến trúc thực của KTHCnet.exe trong gói cập nhật.");
    }

    private static string CreateInstallPathForExecutable(string executablePath)
    {
        bool is64Bit = Is64BitPe(executablePath);
        string root = is64Bit
            ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            : (Environment.Is64BitOperatingSystem
                ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
                : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        if (string.IsNullOrWhiteSpace(root)) throw new DirectoryNotFoundException("Không xác định được Program Files phù hợp với kiến trúc KTHC.");
        string path = Path.GetFullPath(Path.Combine(root, "DTSoft Software Ltd", "PhanMemKTHC_24.2"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static bool Is64BitPe(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        using var reader = new BinaryReader(stream);
        if (reader.ReadUInt16() != 0x5A4D) throw new InvalidDataException("KTHCnet.exe không phải tệp thực thi Windows hợp lệ (thiếu chữ ký MZ).");
        stream.Position = 0x3C;
        int peOffset = reader.ReadInt32();
        if (peOffset < 64 || peOffset > stream.Length - 6) throw new InvalidDataException("Tệp KTHCnet.exe có cấu trúc PE không hợp lệ.");
        stream.Position = peOffset;
        if (reader.ReadUInt32() != 0x00004550) throw new InvalidDataException("Không tìm thấy chữ ký PE hợp lệ trong KTHCnet.exe.");
        ushort machine = reader.ReadUInt16();
        return machine == 0x8664 || machine == 0xAA64 || machine == 0x0200;
    }

    private void AddDownloadCard(Control parent, int x, int y, string title, string key)
    {
        int cardWidth = Math.Max(U(240), parent.ClientSize.Width - U(x) - U(10));
        int cardHeight = key == "toolKBNN" ? 94 : 112;
        var card = MakeCard(U(x), U(y), cardWidth, U(cardHeight));
        card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        Control iconLabel;
        if (key == "toolKBNN")
        {
            iconLabel = CreateSupportIcon("bank", U(64));
            iconLabel.Location = new Point(U(14), U(15));
        }
        else
        {
            iconLabel = new Label
            {
                Text = key == "multiUnit" ? "⚒" : "⊞",
                Font = new Font("Segoe UI Symbol", U(key == "multiUnit" ? 34 : 38), FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 139, 220),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(U(14), U(27)),
                Size = new Size(U(64), U(64))
            };
        }
        var titleLabel = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", U(14), FontStyle.Bold),
            ForeColor = Color.FromArgb(19, 35, 78),
            Location = new Point(U(92), U(22)),
            Size = new Size(Math.Max(U(100), cardWidth - U(390)), U(30)),
            AutoEllipsis = true
        };
        var btn = new Button
        {
            Text = key == "multiUnit" ? "⚒  MỞ CÔNG CỤ" : (key == "toolKBNN" ? "⇩  TẢI TOOL KBNN" : "⇩  TẢI BỘ CÀI"),
            Size = new Size(U(170), U(50)),
            Location = new Point(cardWidth - U(184), U(key == "toolKBNN" ? 22 : 31)),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        StyleButton(btn, true);
        MakeRoundedButton(btn, 10);
        btn.Font = new Font("Segoe UI", U(10.5F), FontStyle.Bold);

        if (key == "multiUnit")
        {
            var toolStatus = new Label
            {
                Text = "Sẵn sàng tải  |  Dung lượng: 12 MB",
                Font = new Font("Segoe UI", U(10.5F)),
                ForeColor = Color.FromArgb(66, 88, 117),
                Location = new Point(U(94), U(65)),
                Size = new Size(Math.Max(U(90), cardWidth - U(390)), U(26)),
                AutoEllipsis = true
            };
            var toolCircle = new CircularProgressControl
            {
                Value = 0,
                Size = new Size(U(76), U(76)),
                BackColor = Color.White,
                Visible = true
            };

            void LayoutMultiUnitCard()
            {
                int rightButtonX = card.ClientSize.Width - btn.Width - U(14);
                int circleX = rightButtonX - toolCircle.Width - U(18);
                btn.Location = new Point(rightButtonX, U(31));
                toolCircle.Location = new Point(circleX, U(18));
                int textWidth = Math.Max(U(85), circleX - toolStatus.Left - U(14));
                titleLabel.Width = textWidth;
                toolStatus.Width = textWidth;
                toolCircle.BringToFront();
            }

            card.Resize += (_, _) => LayoutMultiUnitCard();
            parent.Resize += (_, _) =>
            {
                int newWidth = Math.Max(U(240), parent.ClientSize.Width - U(x) - U(10));
                if (card.Width != newWidth) card.Width = newWidth;
                LayoutMultiUnitCard();
            };
            card.Controls.AddRange([iconLabel, titleLabel, toolStatus, toolCircle, btn]);
            parent.Controls.Add(card);
            LayoutMultiUnitCard();
            btn.Click += (_, _) => { using var form = new MultiUnitForm(); form.ShowDialog(this); };
            return;
        }
        else
        {
            var status = new Label
            {
                Text = "Sẵn sàng tải  |  Dung lượng: đang lấy từ GitHub…",
                Font = new Font("Segoe UI", U(10.5F)),
                ForeColor = Color.FromArgb(66, 88, 117),
                Location = new Point(U(94), U(65)),
                Size = new Size(Math.Max(U(90), cardWidth - U(390)), U(26)),
                AutoEllipsis = true
            };
            downloadStatusLabels[key] = status;

            var openFolderButton = new Button
            {
                Text = "",
                Size = new Size(1, 1),
                Location = new Point(U(240), U(72)),
                Enabled = false,
                Visible = false,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(28, 111, 166),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            openFolderButton.FlatAppearance.BorderColor = Color.FromArgb(202, 214, 226);
            string? completedFolder = null;
            openFolderButton.Click += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(completedFolder) && Directory.Exists(completedFolder))
                    Process.Start(new ProcessStartInfo("explorer.exe", completedFolder) { UseShellExecute = true });
            };

            var circle = new CircularProgressControl
            {
                Value = 0,
                Size = new Size(U(76), U(76)),
                BackColor = Color.White,
                Visible = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            void LayoutCard()
            {
                int rightButtonX = card.ClientSize.Width - btn.Width - U(14);
                int circleX = rightButtonX - circle.Width - U(18);
                btn.Location = new Point(rightButtonX, U(key == "toolKBNN" ? 22 : 31));
                circle.Location = new Point(circleX, U(key == "toolKBNN" ? 9 : 18));
                int textWidth = Math.Max(U(85), circleX - status.Left - U(14));
                titleLabel.Width = textWidth;
                status.Width = textWidth;
                circle.BringToFront();
            }

            card.Resize += (_, _) => LayoutCard();
            parent.Resize += (_, _) =>
            {
                int newWidth = Math.Max(U(240), parent.ClientSize.Width - U(x) - U(10));
                if (card.Width != newWidth) card.Width = newWidth;
                LayoutCard();
            };

            card.Controls.AddRange([iconLabel, titleLabel, status, circle, btn]);
            parent.Controls.Add(card);
            LayoutCard();

            btn.Click += async (_, _) =>
                await DownloadInstallerToChosenFolderAsync(key, btn, circle, status, openFolderButton,
                    folder => completedFolder = folder);
            return;
        }

        parent.Controls.Add(card);
    }

    private async Task RefreshGitHubAssetSizesAsync()
    {
        var assets = new (string Key, string Tag, string Name)[]
        {
            ("installer242", "installer-v24.2", "PhanMemKTHC_24.2.exe"),
            ("installer241", "installer-v24.1", "PhanMemKTHC_24.1.exe"),
            ("toolKBNN", "Tool_ofline_TKT-KBNN", "TKT.Setup.2.0.18.exe")
        };

        try
        {
            // Chỉ gọi API một lần cho cả ba gói; lấy size theo metadata asset của GitHub Release.
            using var request = new HttpRequestMessage(HttpMethod.Get,
                "https://api.github.com/repos/anhnv028cdt516/kthc-update/releases?per_page=50");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var releases = await response.Content.ReadFromJsonAsync<List<GitHubRelease>>() ?? [];

            foreach (var item in assets)
            {
                if (!downloadStatusLabels.TryGetValue(item.Key, out var label) || label.IsDisposed) continue;
                var release = releases.FirstOrDefault(r => r.TagName.Equals(item.Tag, StringComparison.OrdinalIgnoreCase));
                var asset = release?.Assets.FirstOrDefault(a => a.Name.Equals(item.Name, StringComparison.OrdinalIgnoreCase));
                label.Text = asset == null || asset.Size <= 0
                    ? "Sẵn sàng tải  |  Dung lượng: chưa có trên GitHub"
                    : $"Sẵn sàng tải  |  Dung lượng: {FormatAssetSize(asset.Size)}";
            }
        }
        catch
        {
            foreach (var label in downloadStatusLabels.Values)
                if (!label.IsDisposed) label.Text = "Sẵn sàng tải  |  Dung lượng: chưa lấy được từ GitHub";
        }
    }

    private static string FormatAssetSize(long bytes)
    {
        double mb = bytes / 1_000_000d;
        return $"{mb:0.#} MB";
    }

    private async Task DownloadInstallerToChosenFolderAsync(string key, Button downloadButton,
        CircularProgressControl downloadProgress, Label statusLabel, Button openFolderButton,
        Action<string> setCompletedFolder)
    {
        // Tải trực tiếp trong ứng dụng; người dùng chọn thư mục lưu, không mở trình duyệt.
        bool isToolKbnn = key == "toolKBNN";
        bool is242 = key == "installer242";
        string url = isToolKbnn
            ? "https://github.com/anhnv028cdt516/kthc-update/releases/download/Tool_ofline_TKT-KBNN/TKT.Setup.2.0.18.exe"
            : (is242
                ? "https://github.com/anhnv028cdt516/kthc-update/releases/download/installer-v24.2/PhanMemKTHC_24.2.exe"
                : "https://github.com/anhnv028cdt516/kthc-update/releases/download/installer-v24.1/PhanMemKTHC_24.1.exe");
        string fileName = isToolKbnn
            ? "TKT.Setup.2.0.18.exe"
            : (is242 ? "PhanMemKTHC_24.2.exe" : "PhanMemKTHC_24.1.exe");
        string? expectedSha256 = isToolKbnn
            ? "6aab75e4dc7965ccac4028f92f94cac173f4c7918c3dd565145f955b9b66c7aa"
            : null;

        string downloadsFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!Directory.Exists(downloadsFolder))
            downloadsFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        // Hộp thoại Save As hiển thị sẵn tên bộ cài; người dùng chỉ cần chọn thư mục và bấm Save.
        using var saveDialog = new SaveFileDialog
        {
            Title = isToolKbnn ? "Chọn nơi lưu Tool KBNN" : "Chọn nơi lưu bộ cài KTHC " + (is242 ? "24.2" : "24.1"),
            Filter = "Bộ cài KTHC (*.exe)|*.exe",
            DefaultExt = "exe",
            AddExtension = true,
            FileName = fileName,
            InitialDirectory = downloadsFolder,
            OverwritePrompt = false,
            CheckPathExists = true,
            RestoreDirectory = true
        };

        if (saveDialog.ShowDialog(this) != DialogResult.OK ||
            string.IsNullOrWhiteSpace(saveDialog.FileName))
            return;

        // Luôn dùng đúng tên tệp chính thức, kể cả khi người dùng vô tình sửa ô File name.
        string selectedFolder = Path.GetDirectoryName(saveDialog.FileName)
            ?? downloadsFolder;
        string destination = Path.Combine(selectedFolder, fileName);
        if (File.Exists(destination))
        {
            var answer = MessageBox.Show(
                $"Tệp {fileName} đã tồn tại trong thư mục đã chọn. Bạn có muốn ghi đè không?",
                "Xác nhận tải bộ cài", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        try
        {
            downloadButton.Enabled = false;
            openFolderButton.Enabled = false;
            setCompletedFolder("");
            downloadProgress.Value = 1;
            statusLabel.Text = "Đang kết nối GitHub…";

            await DownloadPackageFastAsync(url, destination, (received, total) =>
            {
                int pct = total > 0
                    ? Math.Clamp((int)Math.Floor(received * 100.0 / total), 1, 100)
                    : 1;

                void UpdateDownloadProgress()
                {
                    if (downloadProgress.IsDisposed || statusLabel.IsDisposed) return;
                    downloadProgress.Value = pct;
                    statusLabel.Text = total > 0
                        ? $"Đang tải: {received / 1048576.0:0.0} / {total / 1048576.0:0.0} MB"
                        : $"Đã tải: {received / 1048576.0:0.0} MB";
                }

                if (IsHandleCreated && InvokeRequired)
                {
                    try { BeginInvoke((Action)UpdateDownloadProgress); } catch (InvalidOperationException) { }
                }
                else UpdateDownloadProgress();
            });

            if (!File.Exists(destination) || new FileInfo(destination).Length == 0)
                throw new IOException("Tệp tải về không tồn tại hoặc có dung lượng bằng 0.");

            // Riêng Tool Kho bạc: chỉ xác nhận hoàn tất sau khi SHA-256 trùng mã phát hành.
            if (!string.IsNullOrWhiteSpace(expectedSha256))
            {
                statusLabel.Text = "Đang xác minh SHA-256…";
                using var verifyStream = File.OpenRead(destination);
                string actualSha256 = Convert.ToHexString(await SHA256.HashDataAsync(verifyStream)).ToLowerInvariant();
                if (!actualSha256.Equals(expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 Tool Kho bạc không khớp. Tệp tải về đã bị loại bỏ để bảo đảm an toàn.");
            }

            downloadProgress.Value = 100;
            statusLabel.Text = "Tải hoàn tất · " + destination;
            setCompletedFolder(selectedFolder);
            openFolderButton.Enabled = true;
            MessageBox.Show(
                (isToolKbnn ? "Đã tải Tool KBNN thành công." : "Đã tải bộ cài KTHC thành công.") + "\r\n\r\nNơi lưu: " + destination,
                isToolKbnn ? "Tải Tool KBNN" : "Tải bộ cài KTHC", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            statusLabel.Text = "Tải thất bại";
            try { if (File.Exists(destination)) File.Delete(destination); } catch { }
            MessageBox.Show((isToolKbnn ? "Không tải được Tool KBNN: " : "Không tải được bộ cài KTHC: ") + ex.Message,
                isToolKbnn ? "Tải Tool KBNN" : "Tải bộ cài KTHC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            downloadButton.Enabled = true;
        }
    }

    private static string GetSmartAppControlStatus()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy");
            object? value = key?.GetValue("VerifiedAndReputablePolicyState");
            return Convert.ToInt32(value ?? -1) switch
            {
                0 => "Smart App Control: Đang tắt (Windows 11).",
                1 => "Smart App Control: Đang bật (Enforcement).",
                2 => "Smart App Control: Đang đánh giá (Evaluation).",
                _ => "Smart App Control: Không xác định hoặc phiên bản Windows không hỗ trợ."
            };
        }
        catch { return "Smart App Control: Không đọc được trạng thái."; }
    }

    private async Task CheckAndUpdateAgentAsync()
    {
        string? tempExe = null;
        try
        {
            selfUpdateButton.Enabled = false;
            selfUpdateProgress.Value = 0;
            selfUpdateProgressLabel.Text = "ĐANG KIỂM TRA";
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/anhnv028cdt516/kthc-update/releases?per_page=50");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await http.SendAsync(req);
            response.EnsureSuccessStatusCode();
            var releases = await response.Content.ReadFromJsonAsync<List<GitHubRelease>>() ?? [];
            var release = releases.Where(r => r.TagName.StartsWith("agent-v", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(r => ParseAgentVersion(r.TagName)).FirstOrDefault();
            if (release is null)
                throw new Exception("Chưa có GitHub Release dành riêng cho KTHC UPDATE. Hãy phát hành tag agent-v24.3 với đủ hai tệp KTHCUpdateAgent-win-x86.exe và KTHCUpdateAgent-win-x64.exe.");

            var latest = ParseAgentVersion(release.TagName);
            var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
            if (latest <= current)
            {
                selfUpdateProgress.Value = 0;
                selfUpdateProgressLabel.Text = "ĐÃ MỚI NHẤT";
                MessageBox.Show($"KTHC UPDATE đang ở phiên bản mới nhất ({current}).", "Kiểm tra phiên bản", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Chọn đúng EXE theo kiến trúc hệ điều hành, không phụ thuộc tiến trình đang chạy x86 hay x64.
            string assetName = Environment.Is64BitOperatingSystem
                ? "KTHCUpdateAgent-win-x64.exe"
                : "KTHCUpdateAgent-win-x86.exe";
            var asset = release.Assets.FirstOrDefault(a =>
                a.Name.Equals(assetName, StringComparison.OrdinalIgnoreCase) &&
                a.Digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase));
            if (asset is null)
                throw new Exception($"Release {release.TagName} chưa có tệp {assetName} hoặc thiếu SHA-256 do GitHub cung cấp.");

            selfUpdateProgressLabel.Text = Environment.Is64BitOperatingSystem ? "ĐANG TẢI BẢN 64-BIT" : "ĐANG TẢI BẢN 32-BIT";
            tempExe = Path.Combine(Path.GetTempPath(), "KTHCUpdateAgent_" + Guid.NewGuid().ToString("N") + ".exe");
            await DownloadPackageFastAsync(asset.BrowserDownloadUrl, tempExe, (received, total) =>
            {
                int pct = total > 0 ? (int)Math.Clamp(received * 100.0 / total, 0, 99) : 0;
                void UpdateProgress()
                {
                    if (IsDisposed || selfUpdateProgress.IsDisposed) return;
                    selfUpdateProgress.Value = pct;
                    selfUpdateProgressLabel.Text = total > 0
                        ? $"ĐANG TẢI {pct}%"
                        : "ĐANG TẢI ỨNG DỤNG";
                }
                try
                {
                    if (IsHandleCreated && InvokeRequired) BeginInvoke((Action)UpdateProgress);
                    else UpdateProgress();
                }
                catch (InvalidOperationException) { }
            });

            selfUpdateProgress.Value = 96;
            selfUpdateProgressLabel.Text = "ĐANG XÁC MINH";
            using (var fs = File.OpenRead(tempExe))
            {
                string actual = "sha256:" + Convert.ToHexString(await SHA256.HashDataAsync(fs)).ToLowerInvariant();
                if (!actual.Equals(asset.Digest, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("SHA-256 của bản KTHC UPDATE mới không khớp. Đã hủy cập nhật để bảo vệ máy tính.");
            }

            selfUpdateProgress.Value = 100;
            selfUpdateProgressLabel.Text = "ĐÃ XÁC MINH - ĐANG KHỞI ĐỘNG";
            string currentExe = Environment.ProcessPath ?? throw new Exception("Không xác định được đường dẫn EXE hiện tại.");
            string script = Path.Combine(Path.GetTempPath(), "KTHCUpdateSelf_" + Guid.NewGuid().ToString("N") + ".ps1");
            string ps = "$ErrorActionPreference='Stop'\r\n" +
                "$pidToWait=" + Environment.ProcessId + "\r\n" +
                "$src='" + tempExe.Replace("'", "''") + "'\r\n" +
                "$dst='" + currentExe.Replace("'", "''") + "'\r\n" +
                "try { Wait-Process -Id $pidToWait -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 700; Copy-Item -LiteralPath $src -Destination $dst -Force; Start-Process -FilePath $dst; Remove-Item -LiteralPath $src -Force -ErrorAction SilentlyContinue; Remove-Item -LiteralPath $PSCommandPath -Force } catch { Add-Type -AssemblyName PresentationFramework; [System.Windows.MessageBox]::Show($_.Exception.Message,'KTHC UPDATE - Tự cập nhật thất bại') | Out-Null }\r\n";
            await File.WriteAllTextAsync(script, ps, Encoding.UTF8);
            Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\"") { UseShellExecute = false, CreateNoWindow = true });
            Application.Exit();
        }
        catch (Exception ex)
        {
            selfUpdateProgressLabel.Text = "CẬP NHẬT THẤT BẠI";
            selfUpdateProgress.Value = 0;
            if (!string.IsNullOrWhiteSpace(tempExe))
            {
                try { if (File.Exists(tempExe)) File.Delete(tempExe); } catch { }
            }
            MessageBox.Show(ex.Message, "Tự cập nhật KTHC UPDATE", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally { selfUpdateButton.Enabled = true; }
    }

    private static Version ParseAgentVersion(string tag)
    {
        string raw = tag.StartsWith("agent-v", StringComparison.OrdinalIgnoreCase) ? tag[7..] : "0.0";
        return Version.TryParse(raw, out var v) ? v : new Version(0,0);
    }
    private void AddInfoCard(Control parent, int x, int y, string title, string description, string linkText, string? url)
    {
        int cardWidth = Math.Max(U(240), parent.ClientSize.Width - U(x) - U(10));
        var card = MakeCard(U(x), U(y), cardWidth, U(94));
        card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        string iconKind = title.Contains("ZALO", StringComparison.OrdinalIgnoreCase) ? "zalo" :
            title.Contains("DỰ PHÒNG", StringComparison.OrdinalIgnoreCase) ? "link" : "refresh";
        var icon = CreateSupportIcon(iconKind, U(54));
        icon.Location = new Point(U(16), U(20));
        var separator = new Panel
        {
            BackColor = Color.FromArgb(0, 123, 220),
            Location = new Point(U(82), U(17)),
            Size = new Size(U(3), U(60))
        };
        int infoTextWidth = Math.Max(U(100), cardWidth - U(title.Contains("ZALO", StringComparison.OrdinalIgnoreCase) ? 380 : 290));
        var titleLabel = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", U(13), FontStyle.Bold),
            ForeColor = Color.FromArgb(19, 35, 78),
            Location = new Point(U(102), U(14)),
            Size = new Size(infoTextWidth, U(29)),
            AutoEllipsis = true
        };
        var desc = new Label
        {
            Text = description,
            Font = new Font("Segoe UI", U(10.5F)),
            ForeColor = Color.FromArgb(42, 58, 85),
            Location = new Point(U(103), U(48)),
            Size = new Size(infoTextWidth, U(30)),
            AutoEllipsis = true
        };
        var link = new LinkLabel
        {
            Text = linkText,
            Font = new Font("Segoe UI", U(9.5F), FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(cardWidth - U(174), U(29)),
            Size = new Size(U(158), U(36)),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            LinkColor = Color.FromArgb(19, 61, 105),
            BackColor = Color.FromArgb(242, 248, 255),
            BorderStyle = BorderStyle.FixedSingle,
            Enabled = !string.IsNullOrWhiteSpace(url)
        };
        if (!string.IsNullOrWhiteSpace(url)) link.LinkClicked += (_, _) => OpenExternal(url);
        else link.Visible = false;

        card.Controls.AddRange([icon, separator, titleLabel, desc, link]);
        CircularProgressControl? zaloProgress = null;
        if (iconKind == "zalo")
        {
            zaloProgress = new CircularProgressControl
            {
                Value = 45,
                Size = new Size(U(64), U(64)),
                BackColor = Color.White,
                Visible = true
            };
            card.Controls.Add(zaloProgress);
        }

        void LayoutInfoCard()
        {
            int width = Math.Max(U(240), parent.ClientSize.Width - U(x) - U(10));
            if (card.Width != width) card.Width = width;
            int actionReserve = iconKind == "zalo" ? U(380) : U(290);
            int textWidth = Math.Max(U(100), card.ClientSize.Width - actionReserve);
            titleLabel.Width = textWidth;
            desc.Width = textWidth;
            link.Location = new Point(card.ClientSize.Width - U(174), U(29));
            if (zaloProgress != null)
                zaloProgress.Location = new Point(card.ClientSize.Width - U(260), U(15));
        }

        card.Resize += (_, _) =>
        {
            int actionReserve = iconKind == "zalo" ? U(380) : U(290);
            int textWidth = Math.Max(U(100), card.ClientSize.Width - actionReserve);
            titleLabel.Width = textWidth;
            desc.Width = textWidth;
            link.Location = new Point(card.ClientSize.Width - U(174), U(29));
            if (zaloProgress != null)
                zaloProgress.Location = new Point(card.ClientSize.Width - U(260), U(15));
        };
        parent.Resize += (_, _) => LayoutInfoCard();
        parent.Controls.Add(card);
        LayoutInfoCard();
    }

    private static Panel CreateSupportIcon(string kind, int size)
    {
        var panel = new Panel
        {
            Size = new Size(size, size),
            BackColor = Color.Transparent
        };
        panel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = size / 64f;
            using var blue = new SolidBrush(Color.FromArgb(0, 119, 205));
            using var darkBlue = new Pen(Color.FromArgb(0, 91, 165), 3.8f * k)
            {
                StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
            };
            using var white = new Pen(Color.White, 4.5f * k)
            {
                StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
            };
            using var pale = new SolidBrush(Color.FromArgb(238, 248, 255));

            if (kind == "refresh")
            {
                using var path = new GraphicsPath();
                path.AddArc(13*k, 13*k, 38*k, 38*k, 42, 285);
                g.DrawPath(white, path);
                g.FillPolygon(Brushes.White, new[] { new PointF(47*k, 13*k), new PointF(48*k, 26*k), new PointF(36*k, 22*k) });
                using var path2 = new GraphicsPath();
                path2.AddArc(13*k, 13*k, 38*k, 38*k, 222, 285);
                g.DrawPath(white, path2);
                g.FillPolygon(Brushes.White, new[] { new PointF(17*k, 51*k), new PointF(16*k, 38*k), new PointF(28*k, 42*k) });
                using var bg = new SolidBrush(Color.FromArgb(0, 165, 225));
                using var round = new GraphicsPath();
                float r=12*k;
                round.AddArc(2*k,2*k,r,r,180,90); round.AddArc(62*k-r,2*k,r,r,270,90);
                round.AddArc(62*k-r,62*k-r,r,r,0,90); round.AddArc(2*k,62*k-r,r,r,90,90); round.CloseFigure();
                g.FillPath(bg,round);
                g.DrawPath(white,path); g.FillPolygon(Brushes.White,new[] {new PointF(47*k,13*k),new PointF(48*k,26*k),new PointF(36*k,22*k)});
                g.DrawPath(white,path2); g.FillPolygon(Brushes.White,new[] {new PointF(17*k,51*k),new PointF(16*k,38*k),new PointF(28*k,42*k)});
            }
            else if (kind == "zalo")
            {
                using var bg = new SolidBrush(Color.FromArgb(0, 125, 211));
                using var round = new GraphicsPath();
                float r=12*k;
                round.AddArc(2*k,2*k,r,r,180,90); round.AddArc(62*k-r,2*k,r,r,270,90);
                round.AddArc(62*k-r,62*k-r,r,r,0,90); round.AddArc(2*k,62*k-r,r,r,90,90); round.CloseFigure();
                g.FillPath(bg,round);
                g.FillEllipse(Brushes.White, 9*k, 13*k, 46*k, 34*k);
                g.FillPolygon(Brushes.White,new[]{new PointF(17*k,42*k),new PointF(12*k,54*k),new PointF(29*k,45*k)});
                using var font = new Font("Arial", 12*k, FontStyle.Bold, GraphicsUnit.Pixel);
                using var textBrush = new SolidBrush(Color.FromArgb(0, 116, 198));
                var rect = new RectangleF(8*k,20*k,48*k,22*k);
                g.DrawString("Zalo",font,textBrush,rect,new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center});
            }
            else if (kind == "link")
            {
                using var p = new Pen(Color.FromArgb(0, 105, 190), 5.5f*k) { StartCap=LineCap.Round, EndCap=LineCap.Round };
                g.DrawArc(p, 5*k, 7*k, 35*k, 35*k, 35, 245);
                g.DrawArc(p, 24*k, 22*k, 35*k, 35*k, 215, 245);
                g.DrawLine(p, 22*k, 43*k, 43*k, 22*k);
                g.DrawLine(p, 27*k, 48*k, 48*k, 27*k);
            }
            else if (kind == "bank")
            {
                using var p = new Pen(Color.FromArgb(0, 105, 190), 3.5f*k) { StartCap=LineCap.Square, EndCap=LineCap.Square };
                g.FillPolygon(blue,new[]{new PointF(5*k,20*k),new PointF(32*k,5*k),new PointF(59*k,20*k)});
                g.DrawLine(p,7*k,23*k,57*k,23*k);
                for(int x=13;x<=51;x+=13)
                {
                    g.DrawLine(p,x*k,27*k,x*k,48*k);
                    g.DrawLine(p,(x+5)*k,27*k,(x+5)*k,48*k);
                }
                g.DrawLine(p,7*k,51*k,57*k,51*k);
                g.DrawLine(p,4*k,57*k,60*k,57*k);
            }
            else if (kind == "windows")
            {
                using var p1 = new SolidBrush(Color.FromArgb(0, 130, 213));
                g.FillPolygon(p1,new[]{new PointF(4*k,12*k),new PointF(30*k,8*k),new PointF(30*k,30*k),new PointF(4*k,30*k)});
                g.FillPolygon(p1,new[]{new PointF(34*k,7*k),new PointF(60*k,3*k),new PointF(60*k,30*k),new PointF(34*k,30*k)});
                g.FillPolygon(p1,new[]{new PointF(4*k,34*k),new PointF(30*k,34*k),new PointF(30*k,57*k),new PointF(4*k,53*k)});
                g.FillPolygon(p1,new[]{new PointF(34*k,34*k),new PointF(60*k,34*k),new PointF(60*k,61*k),new PointF(34*k,57*k)});
            }
        };
        return panel;
    }

    private static void OpenExternal(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Không mở được liên kết", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private static Panel MakeCard(int x, int y, int w, int h)
    {
        var card = new Panel
        {
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = Color.White,
            BorderStyle = BorderStyle.None,
            Padding = new Padding(1)
        };
        card.Paint += (_, e) =>
        {
            if (card.Width < 4 || card.Height < 4) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = Math.Min(U(12), Math.Min(card.Width, card.Height) / 3);
            var bounds = new Rectangle(1, 1, card.Width - 3, card.Height - 3);
            using var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, radius * 2, radius * 2, 180, 90);
            path.AddArc(bounds.Right - radius * 2, bounds.Top, radius * 2, radius * 2, 270, 90);
            path.AddArc(bounds.Right - radius * 2, bounds.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
            path.CloseFigure();
            using var pen = new Pen(Color.FromArgb(190, 210, 229), Math.Max(1f, U(1)));
            e.Graphics.DrawPath(pen, path);
        };
        return card;
    }

    private static void MakeRoundedButton(Button button, int radius)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        void ApplyRegion()
        {
            if (button.Width <= 0 || button.Height <= 0) return;
            int d = Math.Min(radius * 2, Math.Min(button.Width, button.Height));
            var path = new GraphicsPath();
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(button.Width - d - 1, 0, d, d, 270, 90);
            path.AddArc(button.Width - d - 1, button.Height - d - 1, d, d, 0, 90);
            path.AddArc(0, button.Height - d - 1, d, d, 90, 90);
            path.CloseFigure();
            var old = button.Region;
            button.Region = new Region(path);
            old?.Dispose();
            path.Dispose();
        }
        button.Resize += (_, _) => ApplyRegion();
        ApplyRegion();
    }

    private static void MakeRoundButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = Color.FromArgb(28, 111, 166);
        button.ForeColor = Color.White;
        void SetCircle()
        {
            var path = new GraphicsPath();
            path.AddEllipse(0, 0, button.Width - 1, button.Height - 1);
            var old = button.Region;
            button.Region = new Region(path);
            old?.Dispose();
            path.Dispose();
        }
        button.Resize += (_, _) => SetCircle();
        SetCircle();
    }

    private static void StyleButton(Button b, bool primary)
    {
        b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(202, 214, 226);
        b.BackColor = primary ? Color.FromArgb(13, 83, 151) : Color.White;
        b.ForeColor = primary ? Color.White : Color.FromArgb(32, 64, 99);
        b.UseVisualStyleBackColor = false;
        b.FlatAppearance.MouseOverBackColor = primary
            ? Color.FromArgb(20, 112, 190)
            : Color.FromArgb(231, 243, 255);
        b.FlatAppearance.MouseDownBackColor = primary
            ? Color.FromArgb(8, 66, 125)
            : Color.FromArgb(211, 231, 251);
        b.Font = new Font("Segoe UI", 9, FontStyle.Bold); b.Cursor = Cursors.Hand;
    }

    private Process OpenKthc()
    {
        if (string.IsNullOrWhiteSpace(installPath)) installPath = DetectInstalledPath();
        var exe = Path.Combine(installPath, "KTHCnet.exe");
        if (!File.Exists(exe))
            throw new FileNotFoundException("Không tìm thấy KTHCnet.exe trong thư mục cài đặt.", exe);
        return Process.Start(new ProcessStartInfo(exe)
        {
            WorkingDirectory = Path.GetDirectoryName(exe)!
        }) ?? throw new InvalidOperationException("Windows không khởi chạy được KTHCnet.exe.");
    }

    private void SetProgress(int value, string status, string detail, int step)
    {
        value = Math.Clamp(value, 0, 100);
        value = Math.Max(progress.Value, value); // Không chạy lùi trong cùng một lượt cập nhật.
        progress.Value = value;
        statusValue.Text = status; detailValue.Text = detail;
        // Các bước kỹ thuật vẫn chạy ở nền; giao diện chỉ hiển thị vòng tròn 0–100%.
    }

    private async Task ShowRollbackDialogAsync()
    {
        if (busy) return;

        try
        {
            // Đọc toàn bộ các trang Release; không giới hạn 5 phiên bản.
            var releases = new List<GitHubRelease>();
            for (int page = 1; ; page++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get,
                    $"https://api.github.com/repos/anhnv028cdt516/kthc-update/releases?per_page=100&page={page}");
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var response = await http.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var batch = await response.Content.ReadFromJsonAsync<List<GitHubRelease>>() ?? [];
                releases.AddRange(batch);
                if (batch.Count < 100) break;
            }

            var candidates = releases
                .Select(release =>
                {
                    string tag = release.TagName ?? "";
                    string rawVersion = tag.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? tag[1..] : "";
                    if (!Version.TryParse(rawVersion, out var parsedVersion)) return null;
                    if (!System.Text.RegularExpressions.Regex.IsMatch(rawVersion, @"^\d+\.\d+(\.\d+)?$")) return null;

                    string assetName = "PhanMemKTHC_" + rawVersion + ".zip";
                    var asset = release.Assets.FirstOrDefault(a =>
                        a.Name.Equals(assetName, StringComparison.OrdinalIgnoreCase));
                    if (asset is null || string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl)) return null;

                    string digest = asset.Digest ?? "";
                    if (!digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return null;
                    string sha256 = digest.Substring(7);
                    if (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit)) return null;

                    string body = release.Body ?? "";
                    string releaseDate = ExtractReleaseField(body, "Ngày phát hành");
                    if (string.IsNullOrWhiteSpace(releaseDate) &&
                        DateTimeOffset.TryParse(release.PublishedAt, out var publishedAt))
                        releaseDate = publishedAt.ToLocalTime().ToString("dd/MM/yyyy");

                    string notes = ExtractReleaseNotes(body);
                    return new RollbackReleaseItem
                    {
                        Version = rawVersion,
                        ParsedVersion = parsedVersion,
                        ReleaseName = string.IsNullOrWhiteSpace(release.Name) ? tag : release.Name,
                        ReleaseDate = string.IsNullOrWhiteSpace(releaseDate) ? "Chưa khai báo ngày phát hành" : releaseDate,
                        ReleaseNotes = string.IsNullOrWhiteSpace(notes) ? "Nhà phát hành chưa cung cấp nội dung cập nhật." : notes,
                        PackageUrl = asset.BrowserDownloadUrl,
                        Sha256 = sha256,
                        Size = asset.Size
                    };
                })
                .Where(x => x is not null)
                .Cast<RollbackReleaseItem>()
                .GroupBy(x => x.Version, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderByDescending(x => x.ParsedVersion)
                .ToList();

            if (candidates.Count == 0)
                throw new InvalidOperationException("Chưa tìm thấy gói ZIP phiên bản nào có đủ URL và SHA-256 hợp lệ trên GitHub Releases.");

            using var dialog = new Form
            {
                Text = "KTHC UPDATE - Lịch sử phiên bản và khôi phục",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                MinimizeBox = false,
                ShowInTaskbar = false,
                MinimumSize = new Size(700, 560),
                Size = new Size(820, 760),
                BackColor = Color.FromArgb(244, 247, 251),
                Font = new Font("Segoe UI", 9.5F)
            };

            var heading = new Label
            {
                Text = "LỊCH SỬ PHIÊN BẢN – KTHC UPDATE",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.FromArgb(19, 35, 78),
                Location = new Point(22, 18),
                Size = new Size(740, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            var description = new Label
            {
                Text = $"Danh sách {candidates.Count} phiên bản có gói ZIP và mã SHA-256 hợp lệ trên GitHub. Chọn phiên bản để xem ngày phát hành và nội dung cập nhật.",
                ForeColor = Color.FromArgb(80, 95, 115),
                Location = new Point(24, 58),
                Size = new Size(750, 42),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            var listPanel = new FlowLayoutPanel
            {
                Location = new Point(22, 108),
                Size = new Size(760, 540),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.FromArgb(244, 247, 251),
                Padding = new Padding(4)
            };
            RollbackReleaseItem? chosen = null;
            var selectionInfo = new Label
            {
                Text = "Chưa chọn phiên bản.",
                ForeColor = Color.FromArgb(80, 95, 115),
                Location = new Point(24, 662),
                Size = new Size(450, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            var cancel = new Button
            {
                Text = "ĐÓNG",
                DialogResult = DialogResult.Cancel,
                Location = new Point(520, 660),
                Size = new Size(110, 42),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            var restore = new Button
            {
                Text = "CẬP NHẬT / KHÔI PHỤC",
                Location = new Point(638, 660),
                Size = new Size(144, 42),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Enabled = false
            };
            StyleButton(cancel, false);
            StyleButton(restore, true);
            restore.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);

            foreach (var item in candidates)
            {
                var card = new Panel
                {
                    Width = 710,
                    Height = 164,
                    Margin = new Padding(4, 4, 4, 10),
                    Padding = new Padding(12),
                    BackColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle,
                    Tag = item
                };
                var versionLabel = new Label
                {
                    Text = "KTHC " + item.Version,
                    Font = new Font("Segoe UI", 13, FontStyle.Bold),
                    ForeColor = Color.FromArgb(19, 35, 78),
                    Location = new Point(12, 10),
                    Size = new Size(260, 28)
                };
                var dateLabel = new Label
                {
                    Text = "Ngày phát hành: " + item.ReleaseDate,
                    Font = new Font("Segoe UI", 9.5F),
                    ForeColor = Color.FromArgb(80, 95, 115),
                    Location = new Point(12, 40),
                    Size = new Size(300, 24)
                };
                var notesLabel = new Label
                {
                    Text = "NỘI DUNG CẬP NHẬT\r\n" + item.ReleaseNotes,
                    Font = new Font("Segoe UI", 9.5F),
                    ForeColor = Color.FromArgb(45, 58, 75),
                    Location = new Point(12, 68),
                    Size = new Size(670, 48),
                    AutoEllipsis = true
                };
                var sizeLabel = new Label
                {
                    Text = "Dung lượng: " + (item.Size / 1_000_000d).ToString("0.#") + " MB  |  SHA-256: hợp lệ",
                    Font = new Font("Segoe UI", 8.5F),
                    ForeColor = Color.FromArgb(95, 108, 124),
                    Location = new Point(12, 120),
                    Size = new Size(420, 22)
                };
                var choose = new Button
                {
                    Text = "CHỌN PHIÊN BẢN NÀY",
                    Location = new Point(475, 116),
                    Size = new Size(205, 34),
                    Tag = item
                };
                StyleButton(choose, false);
                choose.Click += (_, _) =>
                {
                    chosen = item;
                    selectionInfo.Text = "Đã chọn phiên bản: " + item.Version;
                    restore.Enabled = true;
                    foreach (Control control in listPanel.Controls)
                    {
                        if (control is Panel existing)
                        {
                            bool selected = ReferenceEquals(existing.Tag, item);
                            existing.BackColor = selected ? Color.FromArgb(226, 240, 255) : Color.White;
                            foreach (Control child in existing.Controls)
                                if (child is Button button)
                                {
                                    button.Text = selected ? "ĐÃ CHỌN" : "CHỌN PHIÊN BẢN NÀY";
                                    button.BackColor = selected ? Color.FromArgb(13, 83, 151) : Color.White;
                                    button.ForeColor = selected ? Color.White : Color.FromArgb(32, 64, 99);
                                }
                        }
                    }
                };
                card.Controls.AddRange([versionLabel, dateLabel, notesLabel, sizeLabel, choose]);
                listPanel.Controls.Add(card);
            }

            restore.Click += (_, _) =>
            {
                if (chosen is null) return;
                selectedRollbackManifest = new UpdateManifest
                {
                    Version = chosen.Version,
                    PackageUrl = chosen.PackageUrl,
                    Sha256 = chosen.Sha256
                };
                dialog.DialogResult = DialogResult.OK;
                dialog.Close();
            };

            dialog.Controls.AddRange([heading, description, listPanel, selectionInfo, cancel, restore]);
            dialog.CancelButton = cancel;
            dialog.AcceptButton = restore;

            if (dialog.ShowDialog(this) != DialogResult.OK || selectedRollbackManifest is null)
                return;

            var selectedRelease = candidates.First(x => x.Version == selectedRollbackManifest.Version);
            var answer = MessageBox.Show(
                $"Bạn đã chọn phiên bản KTHC {selectedRelease.Version}.\n" +
                $"Ngày phát hành: {selectedRelease.ReleaseDate}\n\n" +
                $"Nội dung cập nhật:\n{selectedRelease.ReleaseNotes}\n\n" +
                "Chương trình sẽ tải gói ZIP, xác minh SHA-256 rồi thay thế các tệp chương trình. " +
                "Cơ sở dữ liệu MDB được giữ nguyên. Bản sao lưu chỉ dùng tạm thời để tự phục hồi nếu quá trình thay thế gặp lỗi.\n\n" +
                "Hãy đóng KTHC và lưu công việc trước khi tiếp tục.",
                "Xác nhận cập nhật / khôi phục phiên bản",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes)
            {
                selectedRollbackManifest = null;
                return;
            }

            // Tự động trở về trang tiến trình trước khi bắt đầu tải và thay thế tệp.
            showUpdateScreen?.Invoke();
            await RunUpdate();
        }
        catch (Exception ex)
        {
            selectedRollbackManifest = null;
            MessageBox.Show("Không tải được lịch sử phiên bản: " + ex.Message,
                "KTHC UPDATE - Lịch sử phiên bản", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string ExtractReleaseField(string body, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        var match = System.Text.RegularExpressions.Regex.Match(
            body, @"(?im)^\s*" + System.Text.RegularExpressions.Regex.Escape(fieldName) + @"\s*:\s*(.+?)\s*$");
        return match.Success ? match.Groups[1].Value.Trim() : "";
    }

    private static string ExtractReleaseNotes(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        var match = System.Text.RegularExpressions.Regex.Match(
            body, @"(?is)Nội dung cập nhật\s*:\s*(.*?)(?:\r?\n\s*(?:Full Changelog|$)|$)");
        string notes = match.Success ? match.Groups[1].Value.Trim() : body.Trim();
        notes = System.Text.RegularExpressions.Regex.Replace(notes, @"(?m)^\s*[-*]\s*", "• ");
        return notes;
    }

    private async Task RunUpdate()
    {
        if (busy) return;
        var rollbackManifest = selectedRollbackManifest;
        selectedRollbackManifest = null;
        busy = true; updateButton.Enabled = false;
        string? temp = null; string? backup = null;
        var replaced = new List<string>(); var created = new List<string>();
        try
        {
            statusValue.Text = "Đang tự tìm thư mục KTHC…";
            try { installPath = DetectInstalledPath(); }
            catch (DirectoryNotFoundException) { installPath = ""; }
            // Người dùng đã chủ động nhấn nút CẬP NHẬT NGAY; không hỏi xác nhận lần hai.
            // Nhắc lưu công việc ngay trên cửa sổ chính, không chặn quy trình bằng hộp thoại.
            progress.Value = 0;
            SetProgress(1, "Đang kiểm tra phiên bản…", "Đang kết nối máy chủ cập nhật. Vui lòng lưu công việc trước khi cập nhật.", 0);
            UpdateManifest manifest;
            if (rollbackManifest is not null)
            {
                manifest = rollbackManifest;
                versionValue.Text = "Phiên bản khôi phục: " + manifest.Version;
            }
            else
            {
                // Luôn yêu cầu manifest mới nhất, tránh CDN/proxy trả về update.json đã lưu cache.
                var manifestUri = new UriBuilder(ManifestUrl)
                {
                    Query = "nocache=" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
                }.Uri;
                using var manifestRequest = new HttpRequestMessage(HttpMethod.Get, manifestUri);
                manifestRequest.Headers.CacheControl = new CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true,
                    MustRevalidate = true
                };
                manifestRequest.Headers.Pragma.ParseAdd("no-cache");
                using var response = await http.SendAsync(manifestRequest, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                manifest = await response.Content.ReadFromJsonAsync<UpdateManifest>()
                    ?? throw new Exception("Thông tin phiên bản không hợp lệ.");
            }
            if (string.IsNullOrWhiteSpace(manifest.Version) || string.IsNullOrWhiteSpace(manifest.PackageUrl) || string.IsNullOrWhiteSpace(manifest.Sha256) || manifest.Sha256.Length != 64 || !manifest.Sha256.All(Uri.IsHexDigit))
                throw new Exception("Thông tin phiên bản thiếu URL gói hoặc mã SHA-256 hợp lệ.");
            versionValue.Text = rollbackManifest is null
                ? "Phiên bản mới: " + manifest.Version
                : "Phiên bản khôi phục: " + manifest.Version;

            temp = Path.Combine(Path.GetTempPath(), "KTHCUpdate_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
            var package = Path.Combine(temp, "PhanMemKTHC_24.2.zip");
            SetProgress(5, "Đang tải gói cập nhật…", "Đang tải dữ liệu từ máy chủ. Vui lòng không tắt chương trình.", 1);
            await DownloadPackageFastAsync(manifest.PackageUrl, package, (received, total) =>
            {
                void UpdateUi()
                {
                    if (total > 0)
                    {
                        int pct = (int)(received * 65.0 / total);
                        SetProgress(5 + pct, "Đang tải gói cập nhật…", $"Đã tải {received / 1048576.0:0.0} / {total / 1048576.0:0.0} MB · tải đa luồng", 1);
                    }
                    else SetProgress(5, "Đang tải gói cập nhật…", $"Đã tải {received / 1048576.0:0.0} MB", 1);
                }
                if (IsHandleCreated && InvokeRequired) BeginInvoke((Action)UpdateUi); else UpdateUi();
            });
            SetProgress(72, "Đang xác minh gói cập nhật…", "Kiểm tra tính toàn vẹn SHA-256.", 2);
            using (var fs = File.OpenRead(package))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(fs));
                if (!actual.Equals(manifest.Sha256, StringComparison.OrdinalIgnoreCase)) throw new Exception("Mã SHA-256 không khớp. Đã hủy cập nhật để bảo vệ phần mềm.");
            }
            var extract = Path.Combine(temp, "extract"); Directory.CreateDirectory(extract); var files = new List<string>();
            using (var archive = ZipFile.OpenRead(package))
            {
                // Hỗ trợ ZIP chứa tệp ở thư mục gốc hoặc nằm dưới một thư mục gốc chung.
                var exeEntry = archive.Entries.FirstOrDefault(e => string.Equals(Path.GetFileName(e.FullName.Replace('\\', '/')), "KTHCnet.exe", StringComparison.OrdinalIgnoreCase));
                if (exeEntry is null) throw new Exception("Không tìm thấy KTHCnet.exe trong gói ZIP.");
                string exeEntryPath = exeEntry.FullName.Replace('\\', '/');
                string packageRootPrefix = exeEntryPath.Contains('/') ? exeEntryPath.Substring(0, exeEntryPath.LastIndexOf('/') + 1) : "";
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string entryName = entry.FullName.Replace('\\', '/');
                    if (!string.IsNullOrEmpty(packageRootPrefix) && entryName.StartsWith(packageRootPrefix, StringComparison.OrdinalIgnoreCase))
                        entryName = entryName.Substring(packageRootPrefix.Length);
                    var rel = SafeRelative(entryName);
                    // Không bao giờ ghi đè cơ sở dữ liệu MDB của đơn vị.
                    if (Path.GetExtension(rel).Equals(".mdb", StringComparison.OrdinalIgnoreCase)) continue;
                    var staged = Path.GetFullPath(Path.Combine(extract, rel)); EnsureInside(extract, staged);
                    Directory.CreateDirectory(Path.GetDirectoryName(staged)!); entry.ExtractToFile(staged, true); files.Add(rel);
                }
            }
            if (files.Count == 0 || !files.Any(x => string.Equals(x, "KTHCnet.exe", StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Gói ZIP không đúng cấu trúc: cần có KTHCnet.exe.");

            if (string.IsNullOrWhiteSpace(installPath))
            {
                var stagedExe = Path.Combine(extract, "KTHCnet.exe");
                installPath = CreateInstallPathForExecutable(stagedExe);
            }
            var install = Path.GetFullPath(installPath);
            Directory.CreateDirectory(install);
            var mainExe = Path.Combine(install, "KTHCnet.exe");

            SetProgress(76, "Đang đóng phần mềm KTHC…", "Đang đóng KTHCnet và EVKey trong đúng thư mục cài đặt để giải phóng tệp.", 2);
            await CloseInstalledProcessesAsync(install);

            SetProgress(80, "Đang sao lưu tệp hiện tại…", "Tạo bản sao lưu tạm trước khi thay thế chương trình.", 2);
            backup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "KTHCUpdate", "Backups", DateTime.Now.ToString("yyyyMMdd_HHmmss")); Directory.CreateDirectory(backup);

            // Sao lưu trước toàn bộ cơ sở dữ liệu MDB và cấu hình hiện có.
            // Nếu ZIP không chứa MDB thì cơ sở dữ liệu được giữ nguyên tại chỗ.
            foreach (var sensitiveFile in Directory.EnumerateFiles(install, "*", SearchOption.AllDirectories)
                .Where(f => Path.GetExtension(f).Equals(".mdb", StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileName(f).Equals("KTHCnet.exe.config", StringComparison.OrdinalIgnoreCase)
                    || Path.GetExtension(f).Equals(".config", StringComparison.OrdinalIgnoreCase)))
            {
                var relative = Path.GetRelativePath(install, sensitiveFile);
                var backupFile = Path.Combine(backup, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(backupFile)!);
                File.Copy(sensitiveFile, backupFile, true);
            }

            try
            {
                int count = 0;
                foreach (var rel in files)
                {
                    var source = Path.Combine(extract, rel); var target = Path.GetFullPath(Path.Combine(install, rel)); EnsureInside(install, target);
                    var backupFile = Path.Combine(backup, rel); Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    if (File.Exists(target)) { Directory.CreateDirectory(Path.GetDirectoryName(backupFile)!); File.Copy(target, backupFile, true); replaced.Add(rel); } else created.Add(rel);
                    File.Copy(source, target, true); count++; SetProgress(80 + (int)(count * 20.0 / files.Count), "Đang cập nhật phần mềm…", $"Đã xử lý {count}/{files.Count} tệp.", 3);
                }
            }
            catch
            {
                foreach (var rel in created) { var target = Path.GetFullPath(Path.Combine(install, rel)); EnsureInside(install, target); try { if (File.Exists(target)) File.Delete(target); } catch { } }
                foreach (var rel in replaced) { var target = Path.GetFullPath(Path.Combine(install, rel)); var backupFile = Path.Combine(backup, rel); EnsureInside(install, target); if (File.Exists(backupFile)) { Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(backupFile, target, true); } }
                throw;
            }
            // Xác nhận tệp khởi chạy đã được ghi đầy đủ trước khi xóa bản sao lưu.
            if (!File.Exists(mainExe) || new FileInfo(mainExe).Length == 0)
                throw new IOException("Không tìm thấy KTHCnet.exe hợp lệ sau khi cập nhật. Cần khôi phục từ bản sao lưu.");

            // Kiểm tra khởi chạy thực tế trước khi xóa bản sao lưu giao dịch.
            // Nếu Windows không mở được KTHC, nhánh catch bên dưới sẽ phục hồi tệp cũ.
            SetProgress(96, "Đang kiểm tra khởi chạy KTHC…", "Kiểm tra KTHCnet.exe sau khi thay thế. Nếu khởi chạy thất bại, chương trình sẽ tự phục hồi.", 3);
            using (var launched = OpenKthc())
            {
                await Task.Delay(1800);
                if (launched.HasExited)
                    throw new InvalidOperationException("KTHCnet.exe đã thoát ngay sau khi khởi chạy. Đã kích hoạt quy trình phục hồi phiên bản trước.");
            }

            // Chỉ giữ bản sao lưu trong giao dịch hiện tại; không lưu bản sao dài hạn sau khi cập nhật thành công.
            string backupCleanupNote = "Bản sao lưu giao dịch đã được dọn sau khi kiểm tra khởi chạy thành công.";
            if (!string.IsNullOrWhiteSpace(backup) && Directory.Exists(backup))
            {
                try { Directory.Delete(backup, true); backup = null; }
                catch (Exception cleanupEx) { backupCleanupNote = "Không xóa được bản sao lưu tạm: " + cleanupEx.Message + "\nVị trí: " + backup; }
            }
            SetProgress(100, "Cập nhật hoàn tất!", $"Đã cập nhật/khôi phục phiên bản {manifest.Version}; {files.Count} tệp. {backupCleanupNote}", 3);
        }
        catch (Exception ex)
        {
            // Nếu có lỗi sau khi đã bắt đầu thay thế, phục hồi các tệp đã đổi từ bản sao lưu.
            if (!string.IsNullOrWhiteSpace(backup) && Directory.Exists(backup))
            {
                foreach (var rel in created)
                {
                    try { var target = Path.GetFullPath(Path.Combine(installPath, rel)); EnsureInside(installPath, target); if (File.Exists(target)) File.Delete(target); } catch { }
                }
                foreach (var rel in replaced)
                {
                    try
                    {
                        var target = Path.GetFullPath(Path.Combine(installPath, rel));
                        var backupFile = Path.Combine(backup, rel); EnsureInside(installPath, target);
                        if (File.Exists(backupFile)) { Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(backupFile, target, true); }
                    }
                    catch { }
                }
            }
            statusValue.Text = "Chưa thể hoàn tất cập nhật"; detailValue.Text = "Vui lòng kiểm tra thông báo lỗi.";
            MessageBox.Show(ex.Message + (backup is null ? "" : "\nBản sao lưu được giữ tại: " + backup), "KTHC UPDATE - Có lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (temp != null) { try { Directory.Delete(temp, true); } catch { } }
            updateButton.Enabled = true; busy = false;
        }
    }

    private async Task CloseInstalledProcessesAsync(string installDirectory)
    {
        string root = Path.GetFullPath(installDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var allowedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "KTHCnet", "EVKey32" };
        var targets = new List<Process>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (!allowedNames.Contains(process.ProcessName)) { process.Dispose(); continue; }
                string? executable = process.MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(executable)) continue;
                string full = Path.GetFullPath(executable);
                if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) targets.Add(process);
                else process.Dispose();
            }
            catch { process.Dispose(); }
        }

        // Đóng cửa sổ bình thường trước để ứng dụng có cơ hội lưu/thoát đúng cách.
        foreach (var process in targets)
        {
            try { if (!process.HasExited) process.CloseMainWindow(); } catch { }
        }
        var deadline = DateTime.UtcNow.AddSeconds(12);
        foreach (var process in targets)
        {
            try
            {
                if (process.HasExited) continue;
                var remaining = deadline - DateTime.UtcNow;
                if (remaining > TimeSpan.Zero) await process.WaitForExitAsync().WaitAsync(remaining);
            }
            catch (TimeoutException) { }
            catch { }
        }

        var stillRunning = targets.Where(p => { try { return !p.HasExited; } catch { return false; } }).ToList();
        if (stillRunning.Count > 0)
        {
            string names = string.Join(", ", stillRunning.Select(p => p.ProcessName).Distinct());
            var choice = MessageBox.Show(
                $"Các ứng dụng sau chưa tự thoát: {names}.\n\nHãy chắc chắn đã lưu công việc. Bạn có cho phép KTHC UPDATE đóng cưỡng bức các tiến trình này để giải phóng tệp cập nhật không?",
                "Xác nhận đóng ứng dụng KTHC", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (choice != DialogResult.Yes)
            {
                foreach (var process in targets) process.Dispose();
                throw new OperationCanceledException("Bạn đã chọn không đóng cưỡng bức ứng dụng. Chưa có tệp cài đặt nào bị thay thế.");
            }
        }

        // Chỉ kết thúc đúng tiến trình KTHCnet/EVKey32 đã xác minh nằm trong thư mục cài đặt.
        foreach (var process in targets)
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                if (!process.HasExited) await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (Exception ex)
            {
                throw new IOException($"Không thể đóng tiến trình {process.ProcessName}. Hãy đóng ứng dụng KTHC/EVKey thủ công rồi thử cập nhật lại. Chi tiết: {ex.Message}");
            }
            finally { process.Dispose(); }
        }
    }

    // Tải đa luồng theo HTTP Range. Dùng 8 luồng mặc định cho gói lớn,
    // thử lại từng phân đoạn khi CDN chập chờn; tự chuyển về tải một luồng
    // nếu máy chủ/proxy không hỗ trợ Range.
    private async Task DownloadPackageFastAsync(string url, string destination, Action<long, long> report)
    {
        const int bufferSize = 2 * 1024 * 1024;
        const int maxWorkers = 6;

        using var probeRequest = new HttpRequestMessage(HttpMethod.Get, url);
        probeRequest.Headers.Range = new RangeHeaderValue(0, 0);
        using var probe = await http.SendAsync(probeRequest, HttpCompletionOption.ResponseHeadersRead);

        if (probe.StatusCode == HttpStatusCode.PartialContent &&
            probe.Content.Headers.ContentRange?.Length is long total && total > 1 &&
            probe.Content.Headers.ContentRange.From == 0 &&
            probe.Content.Headers.ContentRange.To == 0)
        {
            int workers = (int)Math.Clamp(
                (total + (24L * 1024 * 1024) - 1) / (24L * 1024 * 1024), 3, maxWorkers);
            long chunkSize = (total + workers - 1) / workers;
            var chunks = new List<(long Start, long End, string Path)>();
            long received = 0;
            long lastReportTicks = 0;

            void ReportThrottled(long current)
            {
                long now = Stopwatch.GetTimestamp();
                long previous = Interlocked.Read(ref lastReportTicks);
                if (current >= total || now - previous >= Stopwatch.Frequency / 10)
                {
                    if (Interlocked.CompareExchange(ref lastReportTicks, now, previous) == previous)
                        report(Math.Clamp(current, 0, total), total);
                }
            }

            for (int i = 0; i < workers; i++)
            {
                long start = i * chunkSize;
                if (start >= total) break;
                long end = Math.Min(total - 1, start + chunkSize - 1);
                chunks.Add((start, end, destination + $".part{i}"));
            }

            try
            {
                var tasks = chunks.Select(async chunk =>
                {
                    const int maxAttempts = 3;
                    long expected = chunk.End - chunk.Start + 1;
                    Exception? lastError = null;

                    for (int attempt = 1; attempt <= maxAttempts; attempt++)
                    {
                        long chunkReceived = 0;
                        try
                        {
                            if (File.Exists(chunk.Path)) File.Delete(chunk.Path);
                            using var request = new HttpRequestMessage(HttpMethod.Get, url);
                            request.Headers.Range = new RangeHeaderValue(chunk.Start, chunk.End);
                            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                            response.EnsureSuccessStatusCode();

                            var range = response.Content.Headers.ContentRange;
                            if (response.StatusCode != HttpStatusCode.PartialContent ||
                                range?.From != chunk.Start || range?.To != chunk.End || range?.Length != total)
                                throw new HttpRequestException("CDN không trả đúng dải byte được yêu cầu.");

                            await using var input = await response.Content.ReadAsStreamAsync();
                            await using var output = new FileStream(chunk.Path, FileMode.CreateNew,
                                FileAccess.Write, FileShare.None, bufferSize,
                                FileOptions.Asynchronous | FileOptions.SequentialScan);
                            var buffer = new byte[bufferSize];
                            int read;
                            while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
                            {
                                await output.WriteAsync(buffer.AsMemory(0, read));
                                chunkReceived += read;
                                long current = Interlocked.Add(ref received, read);
                                ReportThrottled(current);
                            }

                            await output.FlushAsync();
                            if (chunkReceived != expected)
                                throw new IOException($"Phân đoạn tải thiếu dữ liệu ({chunkReceived}/{expected} byte).");
                            return;
                        }
                        catch (Exception ex)
                        {
                            if (chunkReceived > 0)
                            {
                                long current = Interlocked.Add(ref received, -chunkReceived);
                                ReportThrottled(current);
                            }
                            lastError = ex;
                            try { if (File.Exists(chunk.Path)) File.Delete(chunk.Path); } catch { }
                            if (attempt < maxAttempts)
                                await Task.Delay(TimeSpan.FromMilliseconds(350 * attempt));
                        }
                    }

                    throw new IOException(
                        $"Không tải được phân đoạn {chunk.Start}-{chunk.End} sau {maxAttempts} lần thử.", lastError);
                }).ToArray();

                await Task.WhenAll(tasks);

                await using var final = new FileStream(destination, FileMode.Create, FileAccess.Write,
                    FileShare.None, bufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
                foreach (var chunk in chunks)
                {
                    long expected = chunk.End - chunk.Start + 1;
                    var info = new FileInfo(chunk.Path);
                    if (!info.Exists || info.Length != expected)
                        throw new IOException("Một phân đoạn tải xuống không đủ dung lượng.");

                    await using var part = new FileStream(chunk.Path, FileMode.Open, FileAccess.Read,
                        FileShare.Read, bufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    await part.CopyToAsync(final, bufferSize);
                }

                await final.FlushAsync();
                if (new FileInfo(destination).Length != total)
                    throw new IOException("Tệp sau khi ghép không đủ dung lượng.");
                report(total, total);
                return;
            }
            catch
            {
                try { if (File.Exists(destination)) File.Delete(destination); } catch { }
                using var fallback = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                fallback.EnsureSuccessStatusCode();
                long fallbackTotal = fallback.Content.Headers.ContentLength ?? total;
                await using var fallbackInput = await fallback.Content.ReadAsStreamAsync();
                await using var fallbackOutput = new FileStream(destination, FileMode.Create,
                    FileAccess.Write, FileShare.None, bufferSize,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);
                var fallbackBuffer = new byte[bufferSize];
                long fallbackReceived = 0;
                int fallbackRead;
                while ((fallbackRead = await fallbackInput.ReadAsync(fallbackBuffer.AsMemory(0, fallbackBuffer.Length))) > 0)
                {
                    await fallbackOutput.WriteAsync(fallbackBuffer.AsMemory(0, fallbackRead));
                    fallbackReceived += fallbackRead;
                    ReportThrottled(Math.Min(fallbackReceived, total));
                }
                await fallbackOutput.FlushAsync();
                if (fallbackTotal > 0 && fallbackReceived != fallbackTotal)
                    throw new IOException("Tải dự phòng chưa nhận đủ dữ liệu.");
                report(fallbackReceived, fallbackTotal);
            }
            finally
            {
                foreach (var chunk in chunks)
                    try { if (File.Exists(chunk.Path)) File.Delete(chunk.Path); } catch { }
            }
            return;
        }

        HttpResponseMessage responseToRead = probe;
        if (probe.StatusCode != HttpStatusCode.OK)
            responseToRead = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        using (responseToRead)
        {
            responseToRead.EnsureSuccessStatusCode();
            long totalLength = responseToRead.Content.Headers.ContentLength ?? 0;
            await using var input = await responseToRead.Content.ReadAsStreamAsync();
            await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write,
                FileShare.None, bufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
            var buffer = new byte[bufferSize];
            long receivedSingle = 0;
            int read;
            while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read));
                receivedSingle += read;
                report(receivedSingle, totalLength);
            }
            await output.FlushAsync();
            if (totalLength > 0 && receivedSingle != totalLength)
                throw new IOException("Tải xuống chưa nhận đủ dữ liệu.");
            report(receivedSingle, totalLength);
        }
    }

    private static string SafeRelative(string value)
    {
        var normalized = value.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Contains(':')) throw new Exception("Đường dẫn trong ZIP không hợp lệ: " + value);
        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Any(x => x == "." || x == "..")) throw new Exception("Đường dẫn trong ZIP không an toàn: " + value);
        return Path.Combine(parts);
    }

    private static void EnsureInside(string root, string candidate)
    {
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fullCandidate = Path.GetFullPath(candidate);
        if (!fullCandidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) throw new Exception("Đường dẫn vượt ra ngoài thư mục cài đặt: " + candidate);
    }
}

public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")] public string TagName { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("body")] public string Body { get; set; } = "";
    [JsonPropertyName("published_at")] public string PublishedAt { get; set; } = "";
    [JsonPropertyName("assets")] public List<GitHubAsset> Assets { get; set; } = [];
}
public sealed class GitHubAsset
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("browser_download_url")] public string BrowserDownloadUrl { get; set; } = "";
    [JsonPropertyName("digest")] public string Digest { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
}

public sealed class RollbackReleaseItem
{
    public string Version { get; set; } = "";
    public Version ParsedVersion { get; set; } = new(0, 0);
    public string ReleaseName { get; set; } = "";
    public string ReleaseDate { get; set; } = "";
    public string ReleaseNotes { get; set; } = "";
    public string PackageUrl { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }

    public override string ToString()
        => $"v{Version}  |  {ReleaseDate}  |  {Size / 1_000_000d:0.#} MB";
}


public sealed class MultiUnitForm : Form
{
    private sealed class UnitRow
    {
        public TextBox Key = new();
        public TextBox Mdb = new();
        public TextBox Bat = new();
        public GroupBox Box = new();
        public int Number;
    }

    private readonly TextBox exeBox = new();
    private readonly Label status = new();
    private readonly FlowLayoutPanel rowsPanel = new();
    private readonly List<UnitRow> rows = new();
    private readonly Button addUnit = new();

    public MultiUnitForm()
    {
        Text = "KTHC UPDATE - Công cụ tạo nhiều đơn vị";
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? System.Drawing.SystemIcons.Application;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1050, 820);
        MinimumSize = new Size(900, 680);
        Font = new Font("Segoe UI", 9.5F);
        BackColor = Color.FromArgb(244,247,251);

        var heading = new Label {
            Text = "TẠO TỐI ĐA 5 TỆP CHẠY ĐƠN VỊ",
            Font = new Font("Segoe UI", 16, FontStyle.Bold),
            AutoSize = true, Location = new Point(22, 17),
            ForeColor = Color.FromArgb(35,51,71)
        };
        Controls.Add(heading);

        var create = new Button {
            Text = "TẠO BAT",
            Location = new Point(820, 12), Size = new Size(170, 42),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        Style(create, true);
        create.Click += (_, _) => Generate();
        Controls.Add(create);

        var common = new GroupBox {
            Text = "CHƯƠNG TRÌNH DÙNG CHUNG",
            Location = new Point(18, 65), Size = new Size(1000, 78),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White, ForeColor = Color.FromArgb(35,51,71)
        };
        exeBox.SetBounds(14, 29, 820, 28);
        exeBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        exeBox.ReadOnly = true;
        var chooseExe = new Button {
            Text = "Chọn...", Location = new Point(850, 27),
            Size = new Size(115, 31),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        Style(chooseExe, false);
        chooseExe.Click += (_, _) => BrowseExe();
        common.Controls.AddRange([exeBox, chooseExe]);
        Controls.Add(common);

        status.SetBounds(24, 146, 980, 23);
        status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        status.ForeColor = Color.FromArgb(90,110,130);
        Controls.Add(status);

        addUnit.Text = "+ THÊM ĐƠN VỊ";
        addUnit.SetBounds(22, 174, 160, 34);
        Style(addUnit, false);
        addUnit.Click += (_, _) => AddUnitRow();
        Controls.Add(addUnit);

        rowsPanel.Location = new Point(18, 215);
        rowsPanel.Size = new Size(1000, 510);
        rowsPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        rowsPanel.AutoScroll = true;
        rowsPanel.FlowDirection = FlowDirection.TopDown;
        rowsPanel.WrapContents = false;
        rowsPanel.BackColor = Color.FromArgb(244,247,251);
        Controls.Add(rowsPanel);

        AutoDetectExe();
        AddUnitRow();
    }

    private static void Style(Button b, bool primary)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(202,214,226);
        b.BackColor = primary ? Color.FromArgb(28,111,166) : Color.White;
        b.ForeColor = primary ? Color.White : Color.FromArgb(49,75,101);
        b.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
    }

    private void AddUnitRow()
    {
        if (rows.Count >= 5)
        {
            MessageBox.Show("Chỉ được tạo tối đa 5 đơn vị trong một lần.", "KTHC UPDATE",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int n = rows.Count + 1;
        var row = new UnitRow { Number = n };
        row.Box = new GroupBox {
            Text = $"ĐƠN VỊ {n}", Width = 950, Height = 160,
            Margin = new Padding(3, 3, 3, 8),
            BackColor = Color.White, ForeColor = Color.FromArgb(35,51,71),
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
        };

        AddField(row.Box, "Tệp bản quyền (.key)", row.Key, 28, () => BrowseKey(row.Key));
        AddField(row.Box, "Cơ sở dữ liệu (.mdb)", row.Mdb, 68, () => BrowseMdb(row.Mdb));
        AddField(row.Box, "Tên tệp BAT (chỉ nhập tên)", row.Bat, 108, null);

        rows.Add(row);
        rowsPanel.Controls.Add(row.Box);
        addUnit.Enabled = rows.Count < 5;
        addUnit.Text = rows.Count < 5 ? $"+ THÊM ĐƠN VỊ ({rows.Count}/5)" : "ĐÃ ĐỦ 5 ĐƠN VỊ";
    }

    private static void AddField(Control parent, string label, TextBox box, int y, Action? browse)
    {
        var l = new Label {
            Text = label, Location = new Point(14, y + 5),
            AutoSize = true, ForeColor = Color.FromArgb(49,75,101)
        };
        box.SetBounds(205, y, 650, 27);
        box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        parent.Controls.AddRange([l, box]);
        if (browse != null)
        {
            var btn = new Button {
                Text = "Chọn...", Location = new Point(865, y - 1),
                Size = new Size(72, 29), Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            Style(btn, false);
            btn.Click += (_, _) => browse();
            parent.Controls.Add(btn);
        }
        else
        {
            box.Width = 710;
        }
    }

    private void BrowseKey(TextBox target)
    {
        using var d = new OpenFileDialog {
            Filter = "Tệp bản quyền (*.key)|*.key",
            InitialDirectory = Directory.Exists(@"C:\Caditsys\ten")
                ? @"C:\Caditsys\ten"
                : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        if (d.ShowDialog(this) == DialogResult.OK) target.Text = d.FileName;
    }

    private void BrowseMdb(TextBox target)
    {
        using var d = new OpenFileDialog {
            Filter = "Cơ sở dữ liệu KTHC (*.mdb)|*.mdb",
            FileName = "KTHCCLK_24.mdb"
        };
        if (d.ShowDialog(this) == DialogResult.OK) target.Text = d.FileName;
    }

    private void BrowseBat(TextBox target, int n)
    {
        using var d = new SaveFileDialog {
            Title = $"Lưu BAT đơn vị {n}",
            Filter = "Windows Batch (*.bat)|*.bat",
            DefaultExt = "bat", AddExtension = true,
            FileName = $"DonVi{n}_KTHC.bat",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            OverwritePrompt = true
        };
        if (d.ShowDialog(this) == DialogResult.OK) target.Text = d.FileName;
    }

    private void BrowseExe()
    {
        using var d = new OpenFileDialog {
            Filter = "KTHCnet.exe|KTHCnet.exe",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
        };
        if (d.ShowDialog(this) == DialogResult.OK)
        {
            exeBox.Text = d.FileName;
            status.Text = "Đã chọn KTHCnet.exe dùng chung cho tất cả đơn vị.";
        }
    }

    private void AutoDetectExe()
    {
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        bool is64 = Environment.Is64BitOperatingSystem;

        var roots = (is64 ? new[] { pf86, pf } : new[] { pf })
            .Where(x => !string.IsNullOrWhiteSpace(x) && Directory.Exists(x))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var candidates = new List<string>();
        foreach (var root in roots)
        {
            // Ưu tiên đúng thư mục phiên bản 24.2 theo đường dẫn cài đặt mặc định.
            string exact = Path.Combine(root, "DTSoft Software Ltd", "PhanMemKTHC_24.2", "KTHCnet.exe");
            if (File.Exists(exact)) candidates.Add(exact);

            string vendor = Path.Combine(root, "DTSoft Software Ltd");
            if (!Directory.Exists(vendor)) continue;
            foreach (var dir in Directory.GetDirectories(vendor, "Phan*", SearchOption.TopDirectoryOnly))
            {
                string exe = Path.Combine(dir, "KTHCnet.exe");
                if (File.Exists(exe)) candidates.Add(exe);
            }
        }

        candidates = candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        // Nếu có bản 24.2, luôn chọn bản đó; ưu tiên Program Files (x86) trên Windows 64-bit
        // vì đây là vị trí cài đặt KTHC đã được xác nhận.
        string? preferred = candidates.FirstOrDefault(x =>
            x.Contains("PhanMemKTHC_24.2", StringComparison.OrdinalIgnoreCase) &&
            (is64 ? x.StartsWith(pf86, StringComparison.OrdinalIgnoreCase)
                  : x.StartsWith(pf, StringComparison.OrdinalIgnoreCase)));
        preferred ??= candidates.FirstOrDefault(x =>
            x.Contains("PhanMemKTHC_24.2", StringComparison.OrdinalIgnoreCase));
        preferred ??= candidates.FirstOrDefault();

        if (preferred != null)
        {
            exeBox.Text = preferred;
            status.Text = $"Đã tự chọn KTHCnet.exe ({(is64 ? "Windows 64-bit" : "Windows 32-bit")}). Dùng chung cho tối đa 5 đơn vị.";
        }
        else
        {
            status.Text = $"Không tìm thấy KTHCnet.exe trong Program Files ({(is64 ? "64-bit" : "32-bit")}). Hãy nhấn Chọn...";
        }
    }

    private void Generate()
    {
        try
        {
            string exe = Path.GetFullPath(exeBox.Text.Trim());
            if (!File.Exists(exe) || !Path.GetFileName(exe).Equals("KTHCnet.exe", StringComparison.OrdinalIgnoreCase))
                throw new Exception("Không tìm thấy KTHCnet.exe dùng chung. Hãy kiểm tra hoặc nhấn Chọn...");

            var selected = new List<(string Key, string Mdb, string BatName, int N)>();
            foreach (var r in rows)
            {
                bool any = !string.IsNullOrWhiteSpace(r.Key.Text) ||
                           !string.IsNullOrWhiteSpace(r.Mdb.Text) ||
                           !string.IsNullOrWhiteSpace(r.Bat.Text);
                if (!any) continue;

                if (string.IsNullOrWhiteSpace(r.Key.Text) ||
                    string.IsNullOrWhiteSpace(r.Mdb.Text) ||
                    string.IsNullOrWhiteSpace(r.Bat.Text))
                    throw new Exception($"Đơn vị {r.Number}: cần chọn đủ KEY, MDB và nhập tên tệp BAT.");

                string key = Path.GetFullPath(r.Key.Text.Trim());
                string mdb = Path.GetFullPath(r.Mdb.Text.Trim());
                string batName = Path.GetFileName(r.Bat.Text.Trim());
                if (!File.Exists(key) || !Path.GetExtension(key).Equals(".key", StringComparison.OrdinalIgnoreCase))
                    throw new Exception($"Đơn vị {r.Number}: tệp KEY không hợp lệ.");
                if (!File.Exists(mdb) || !Path.GetExtension(mdb).Equals(".mdb", StringComparison.OrdinalIgnoreCase))
                    throw new Exception($"Đơn vị {r.Number}: tệp MDB không hợp lệ.");
                if (string.IsNullOrWhiteSpace(batName) || batName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    throw new Exception($"Đơn vị {r.Number}: tên tệp BAT không hợp lệ.");
                if (batName.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))
                    batName = batName[..^4];
                if (string.IsNullOrWhiteSpace(batName))
                    throw new Exception($"Đơn vị {r.Number}: vui lòng nhập tên tệp BAT.");

                selected.Add((key, mdb, batName, r.Number));
            }

            if (selected.Count == 0)
                throw new Exception("Hãy nhập thông tin cho ít nhất một đơn vị.");

            // Chọn nơi lưu riêng cho từng BAT. Chưa ghi tệp nào cho đến khi người dùng
            // đã chọn đủ vị trí, tránh tạo ra một phần khi người dùng bấm Cancel.
            var targets = new List<(string Key, string Mdb, string Bat, int N)>();
            foreach (var u in selected)
            {
                using var dialog = new SaveFileDialog
                {
                    Title = $"Chọn nơi lưu BAT - Đơn vị {u.N}",
                    Filter = "Windows Batch (*.bat)|*.bat",
                    DefaultExt = "bat",
                    AddExtension = true,
                    OverwritePrompt = true,
                    FileName = u.BatName + ".bat",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                };
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                string target = dialog.FileName;
                if (!target.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))
                    target += ".bat";
                targets.Add((u.Key, u.Mdb, target, u.N));
            }

            if (targets.Select(x => x.Bat).Distinct(StringComparer.OrdinalIgnoreCase).Count() != targets.Count)
                throw new Exception("Các đơn vị phải lưu thành những tệp BAT có tên/đường dẫn khác nhau.");

            var made = new List<string>();
            var errors = new List<string>();
            foreach (var u in targets)
            {
                WriteBat(u.Key, u.Mdb, exe, u.Bat, u.N);
                made.Add(u.Bat);

                try
                {
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    Directory.CreateDirectory(desktop);
                    string shortcut = Path.Combine(desktop, Path.GetFileNameWithoutExtension(u.Bat) + ".lnk");
                    string icon = Path.Combine(Path.GetDirectoryName(exe)!, "logo.ico");
                    CreateShortcut(shortcut, u.Bat, Path.GetDirectoryName(u.Bat)!, File.Exists(icon) ? icon : exe);
                }
                catch (Exception ex2)
                {
                    errors.Add(Path.GetFileName(u.Bat) + ": " + ex2.Message);
                }
            }

            string msg = $"Đã tạo {made.Count} tệp BAT:\r\n\r\n" + string.Join("\r\n", made);
            msg += errors.Count == 0
                ? "\r\n\r\nĐã tạo shortcut Desktop cho các đơn vị."
                : "\r\n\r\nLỗi shortcut:\r\n" + string.Join("\r\n", errors);
            msg += "\r\n\r\nLưu ý: Các BAT cùng sử dụng C:\\Caditsys\\Tkh.key và CaseDuLieu_24.txt. Chạy từng đơn vị, không chạy đồng thời.";
            MessageBox.Show(msg, "Tạo BAT nhiều đơn vị", MessageBoxButtons.OK,
                errors.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không tạo được BAT", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static void WriteBat(string sourceKey, string mdb, string exe, string batPath, int unitNumber)
    {
        string ps =
            "$ErrorActionPreference='Stop'\r\n" +
            "$srcKey='" + Ps(sourceKey) + "'\r\n" +
            "$dstDir='C:\\Caditsys'\r\n" +
            "$dstKey=Join-Path $dstDir 'Tkh.key'\r\n" +
            "$dbPath='" + Ps(mdb) + "'\r\n" +
            "$config=Join-Path $dstDir 'CaseDuLieu_24.txt'\r\n" +
            "$app='" + Ps(exe) + "'\r\n" +
            "try {\r\n" +
            " if (!(Test-Path -LiteralPath $srcKey -PathType Leaf)) { throw 'Khong tim thay KEY.' }\r\n" +
            " if (!(Test-Path -LiteralPath $dbPath -PathType Leaf)) { throw 'Khong tim thay MDB.' }\r\n" +
            " if (!(Test-Path -LiteralPath $app -PathType Leaf)) { throw 'Khong tim thay KTHCnet.exe.' }\r\n" +
            " New-Item -ItemType Directory -Path $dstDir -Force | Out-Null\r\n" +
            " Copy-Item -LiteralPath $srcKey -Destination $dstKey -Force\r\n" +
            " [System.IO.File]::WriteAllText($config,$dbPath,[System.Text.Encoding]::Default)\r\n" +
            " Start-Process -FilePath $app -WorkingDirectory (Split-Path -Parent $app)\r\n" +
            "} catch { Write-Host $_.Exception.Message -ForegroundColor Red; Read-Host 'Nhan Enter de dong'; exit 1 }\r\n";

        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
        string title = Path.GetFileNameWithoutExtension(batPath).Replace("\r", "").Replace("\n", "");
        string bat = "@echo off\r\nsetlocal\r\ntitle KTHC - " + title +
            "\r\necho Dang nap cau hinh don vi " + unitNumber + "...\r\n" +
            "%SystemRoot%\\System32\\WindowsPowerShell\\v1.0\\powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -EncodedCommand " +
            encoded + "\r\nif errorlevel 1 (echo Loi khoi tao KTHC. & pause)\r\nendlocal\r\n";

        string? dir = Path.GetDirectoryName(batPath);
        if (string.IsNullOrWhiteSpace(dir))
            throw new Exception("Không xác định được thư mục lưu BAT.");
        Directory.CreateDirectory(dir);
        File.WriteAllText(batPath, bat, new UTF8Encoding(false));
        if (!File.Exists(batPath) || new FileInfo(batPath).Length == 0)
            throw new IOException("Không ghi được tệp BAT: " + batPath);
    }

    private static string Ps(string value) => value.Replace("'", "''");

    private static void CreateShortcut(string path, string target, string working, string icon)
    {
        // Tạo shortcut thông thường bằng Windows Script Host.
        Type? t = Type.GetTypeFromProgID("WScript.Shell");
        if (t is null) throw new Exception("Windows Script Host không khả dụng.");

        object? shellObject = null, linkObject = null;
        try
        {
            shellObject = Activator.CreateInstance(t);
            dynamic shell = shellObject!;
            dynamic link = shell.CreateShortcut(path);
            linkObject = link;
            link.TargetPath = target;
            link.WorkingDirectory = working;
            link.IconLocation = icon + ",0";
            link.Save();
        }
        finally
        {
            if (linkObject != null && System.Runtime.InteropServices.Marshal.IsComObject(linkObject))
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(linkObject);
            if (shellObject != null && System.Runtime.InteropServices.Marshal.IsComObject(shellObject))
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shellObject);
        }

        // Đặt cờ Run as administrator trực tiếp vào thuộc tính của shortcut (.lnk).
        // SLDF_RUNAS_USER = 0x00002000: tương đương tích chọn
        // Properties > Shortcut > Advanced > Run as administrator.
        object? shellLinkObject = null;
        try
        {
            shellLinkObject = new ShellLinkCom();
            var persist = (IPersistFileNative)shellLinkObject;
            persist.Load(path, 0);

            var dataList = (IShellLinkDataListNative)shellLinkObject;
            dataList.GetFlags(out uint flags);
            dataList.SetFlags(flags | 0x00002000);

            persist.Save(path, true);
        }
        catch (Exception ex)
        {
            throw new Exception(
                "Đã tạo shortcut nhưng không thiết lập được thuộc tính 'Run as administrator'. " +
                "Hãy kiểm tra quyền Windows hoặc chính sách hệ thống. Chi tiết: " + ex.Message, ex);
        }
        finally
        {
            if (shellLinkObject != null &&
                System.Runtime.InteropServices.Marshal.IsComObject(shellLinkObject))
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shellLinkObject);
        }
    }

    [System.Runtime.InteropServices.ComImport]
    [System.Runtime.InteropServices.Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkCom { }

    [System.Runtime.InteropServices.ComImport]
    [System.Runtime.InteropServices.Guid("45E2B4AE-B1C3-11D0-B92F-00A0C90312E1")]
    [System.Runtime.InteropServices.InterfaceType(
        System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkDataListNative
    {
        void AddDataBlock(IntPtr dataBlock);
        void CopyDataBlock(uint signature, out IntPtr dataBlock);
        void RemoveDataBlock(uint signature);
        void GetFlags(out uint flags);
        void SetFlags(uint flags);
    }

    [System.Runtime.InteropServices.ComImport]
    [System.Runtime.InteropServices.Guid("0000010B-0000-0000-C000-000000000046")]
    [System.Runtime.InteropServices.InterfaceType(
        System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFileNative
    {
        void GetClassID(out Guid classId);
        [System.Runtime.InteropServices.PreserveSig]
        int IsDirty();
        void Load(
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]
            string fileName, uint mode);
        void Save(
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]
            string fileName, [System.Runtime.InteropServices.MarshalAs(
                System.Runtime.InteropServices.UnmanagedType.Bool)] bool remember);
        void SaveCompleted(
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]
            string fileName);
        void GetCurFile(
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]
            out string fileName);
    }
}



/// <summary>
/// Hộp đăng nhập cục bộ cho khu vực Bộ cài đặt và Công cụ.
/// Không ghi thông tin đăng nhập ra tệp, Registry hoặc bộ nhớ lưu trữ.
/// </summary>
internal sealed class LoginDialog : Form
{
    private readonly TextBox usernameBox = new();
    private readonly TextBox passwordBox = new();

    public LoginDialog()
    {
        Text = "Đăng nhập - KTHC UPDATE";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(390, 250);
        BackColor = Color.FromArgb(244, 247, 251);
        Font = new Font("Segoe UI", 10F);

        var title = new Label
        {
            Text = "ĐĂNG NHẬP",
            Font = new Font("Segoe UI", 17F, FontStyle.Bold),
            ForeColor = Color.FromArgb(19, 55, 98),
            AutoSize = true,
            Location = new Point(24, 18)
        };
        var userLabel = new Label
        {
            Text = "Tên đăng nhập",
            AutoSize = true,
            Location = new Point(26, 68)
        };
        usernameBox.Location = new Point(26, 91);
        usernameBox.Size = new Size(338, 30);
        usernameBox.MaxLength = 64;

        var passLabel = new Label
        {
            Text = "Mật khẩu",
            AutoSize = true,
            Location = new Point(26, 130)
        };
        passwordBox.Location = new Point(26, 153);
        passwordBox.Size = new Size(338, 30);
        passwordBox.UseSystemPasswordChar = true;
        passwordBox.MaxLength = 64;

        var cancel = new Button
        {
            Text = "HỦY",
            DialogResult = DialogResult.Cancel,
            Location = new Point(174, 199),
            Size = new Size(88, 34)
        };
        var login = new Button
        {
            Text = "ĐĂNG NHẬP",
            Location = new Point(270, 199),
            Size = new Size(94, 34),
            BackColor = Color.FromArgb(13, 83, 151),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        login.FlatAppearance.BorderSize = 0;
        login.Click += (_, _) => ValidateCredentials();

        Controls.AddRange([title, userLabel, usernameBox, passLabel, passwordBox, cancel, login]);
        AcceptButton = login;
        CancelButton = cancel;
        Shown += (_, _) => usernameBox.Focus();
    }

    private void ValidateCredentials()
    {
        bool validUser = string.Equals(usernameBox.Text, "ak", StringComparison.Ordinal);
        bool validPassword = string.Equals(passwordBox.Text, "ak1", StringComparison.Ordinal);

        if (validUser && validPassword)
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        MessageBox.Show(this, "Tên đăng nhập hoặc mật khẩu không đúng.",
            "Không thể đăng nhập", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        passwordBox.Clear();
        passwordBox.Focus();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        // Xóa nội dung ô nhập ngay khi hộp thoại đóng.
        usernameBox.Clear();
        passwordBox.Clear();
        base.OnFormClosed(e);
    }
}

public sealed class CircularProgressControl : Control
{
    private int targetValue;
    private float displayValue;
    private readonly System.Windows.Forms.Timer animationTimer;

    public int Value
    {
        get => targetValue;
        set { targetValue = Math.Clamp(value, 0, 100); if (!animationTimer.Enabled) animationTimer.Start(); }
    }

    public CircularProgressControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        BackColor = Color.White;
        animationTimer = new System.Windows.Forms.Timer { Interval = 16 };
        animationTimer.Tick += (_, _) =>
        {
            float difference = targetValue - displayValue;
            if (Math.Abs(difference) < 0.35f) displayValue = targetValue;
            else displayValue += difference * 0.16f;
            Invalidate();
            if (Math.Abs(targetValue - displayValue) < 0.01f) animationTimer.Stop();
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        float stroke = Math.Max(5f, Width * 0.068f);
        float inset = stroke / 2f + 2f;
        var rect = new RectangleF(inset, inset,
            Math.Max(1, Width - inset * 2),
            Math.Max(1, Height - inset * 2));

        // Nền vòng tròn xanh nhạt luôn hiện rõ khi đang chờ.
        using var track = new Pen(Color.FromArgb(202, 222, 237), stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        using var arc = new Pen(
            targetValue >= 100 ? Color.FromArgb(32, 145, 65) : Color.FromArgb(28, 111, 166),
            stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        e.Graphics.DrawArc(track, rect, -90, 359.9f);
        if (displayValue > 0.1f)
            e.Graphics.DrawArc(arc, rect, -90, 3.6f * displayValue);

        using var font = new Font("Segoe UI", Math.Max(9f, Width * 0.145f), FontStyle.Bold);
        using var brush = new SolidBrush(Color.FromArgb(35, 51, 71));
        string text = ((int)Math.Round(displayValue)).ToString() + "%";
        var size = e.Graphics.MeasureString(text, font);
        e.Graphics.DrawString(text, font, brush,
            (Width - size.Width) / 2f,
            (Height - size.Height) / 2f - 1f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) animationTimer.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class UpdateManifest
{
    public string Version { get; set; } = "";
    public string PackageUrl { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public List<string> Files { get; set; } = [];
}


/// <summary>
/// Thanh tiến trình dạng vòng tròn, hiển thị phần trăm tải ở chính giữa.
/// </summary>

