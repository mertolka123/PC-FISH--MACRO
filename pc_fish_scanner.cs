using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal sealed class PcFishScannerApp : Form
{
    private const int RefWidth = 889;
    private const int RefHeight = 837;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const int VkF6 = 0x75;
    private const int VkF7 = 0x76;
    private const int VkF8 = 0x77;
    private const int VkEscape = 0x1B;
    private readonly Bitmap aquariumTemplate;
    private readonly Bitmap breedingTemplate;
    private readonly Bitmap pickerTemplate;
    private readonly Bitmap basicLabelTemplate;
    private readonly Bitmap commonLabelTemplate;
    private readonly Label status;
    private readonly Label detail;
    private readonly System.Windows.Forms.Timer breedTimer;
    private bool autoBreeding;
    private Detection lastAquarium;
    private Detection lastBreeding;
    private Detection lastPicker;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, int vk);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);

    private sealed class Detection
    {
        public Point Location;
        public int Width;
        public int Height;
        public double Confidence;
        public Detection(Point p, int w, int h, double confidence)
        { Location = p; Width = w; Height = h; Confidence = confidence; }
    }

    private sealed class FishChoice
    {
        public int Index;
        public int Rank;
        public Point ClickPoint;
        public FishChoice(int index, int rank, Point clickPoint)
        { Index = index; Rank = rank; ClickPoint = clickPoint; }
    }

    public PcFishScannerApp()
    {
        Text = "PC FISH Control Center";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(820, 560);
        MinimumSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(7, 18, 31);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10F, FontStyle.Regular);
        DoubleBuffered = true;

        aquariumTemplate = LoadTemplate("AquariumHeader");
        breedingTemplate = LoadTemplate("BreedingHeader");
        pickerTemplate = LoadTemplate("PickerHeader");
        basicLabelTemplate = LoadTemplate("BasicLabel");
        commonLabelTemplate = LoadTemplate("CommonLabel");

        TableLayoutPanel root = new TableLayoutPanel();
        root.Dock = DockStyle.Fill;
        root.ColumnCount = 1;
        root.RowCount = 3;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
        root.BackColor = BackColor;
        Controls.Add(root);

        Panel header = new Panel();
        header.Dock = DockStyle.Fill;
        header.BackColor = Color.FromArgb(12, 35, 57);
        header.Padding = new Padding(24, 16, 24, 12);
        root.Controls.Add(header, 0, 0);

        Label title = new Label();
        title.Text = "PC FISH";
        title.Font = new Font("Segoe UI", 23F, FontStyle.Bold);
        title.ForeColor = Color.FromArgb(91, 220, 255);
        title.Location = new Point(22, 8);
        title.Size = new Size(220, 38);
        header.Controls.Add(title);

        Label help = new Label();
        help.Text = "CONTROL CENTER     /     UI SCANNER + AUTOMATION";
        help.Location = new Point(26, 52);
        help.Size = new Size(520, 20);
        help.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        help.ForeColor = Color.FromArgb(150, 179, 201);
        header.Controls.Add(help);

        Panel body = new Panel();
        body.Dock = DockStyle.Fill;
        body.Padding = new Padding(18, 16, 18, 12);
        body.BackColor = BackColor;
        root.Controls.Add(body, 0, 1);

        TableLayoutPanel columns = new TableLayoutPanel();
        columns.Dock = DockStyle.Fill;
        columns.ColumnCount = 2;
        columns.RowCount = 1;
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57F));
        columns.BackColor = BackColor;
        body.Controls.Add(columns);

        Panel scanCard = MakeCard("01   /   SCREEN SCANNER");
        scanCard.Dock = DockStyle.Fill;
        scanCard.Margin = new Padding(0, 0, 12, 0);
        columns.Controls.Add(scanCard, 0, 0);

        status = new Label();
        status.Text = "READY TO SCAN";
        status.Location = new Point(20, 60);
        status.Size = new Size(280, 30);
        status.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        status.ForeColor = Color.FromArgb(110, 228, 185);
        scanCard.Controls.Add(status);

        detail = new Label();
        detail.Text = "PC FISH can be anywhere on your desktop.\r\nDetected panels and screen positions show here.";
        detail.Location = new Point(20, 101);
        detail.Size = new Size(285, 96);
        detail.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
        detail.ForeColor = Color.FromArgb(179, 202, 219);
        scanCard.Controls.Add(detail);

        Label scanNote = new Label();
        scanNote.Text = "Scans all visible monitors and recognizes the aquarium, breeding, and fish picker panels.";
        scanNote.Location = new Point(20, 205);
        scanNote.Size = new Size(285, 64);
        scanNote.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
        scanNote.ForeColor = Color.FromArgb(126, 158, 182);
        scanCard.Controls.Add(scanNote);

        Button scanButton = MakeButton("SCAN PC FISH", ScanNow, 280);
        scanButton.Location = new Point(20, 286);
        scanButton.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        scanCard.Controls.Add(scanButton);

        TableLayoutPanel actions = new TableLayoutPanel();
        actions.Dock = DockStyle.Fill;
        actions.ColumnCount = 1;
        actions.RowCount = 2;
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        actions.BackColor = BackColor;
        columns.Controls.Add(actions, 1, 0);

        Panel breedCard = MakeCard("02   /   BREEDING");
        breedCard.Dock = DockStyle.Fill;
        breedCard.Margin = new Padding(0, 0, 0, 8);
        actions.Controls.Add(breedCard, 0, 0);

        Label breedText = new Label();
        breedText.Text = "Choose the best available pair and repeat after the cooldown.";
        breedText.Location = new Point(20, 58);
        breedText.Size = new Size(380, 28);
        breedText.ForeColor = Color.FromArgb(179, 202, 219);
        breedCard.Controls.Add(breedText);

        Button breedButton = MakeButton("START AUTO BREED", delegate { StartBreeding(); }, 190);
        breedButton.Location = new Point(20, 102);
        breedButton.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        breedCard.Controls.Add(breedButton);

        Button stopButton = MakeButton("STOP", delegate { StopBreeding(); }, 105);
        stopButton.Location = new Point(222, 102);
        stopButton.BackColor = Color.FromArgb(92, 48, 65);
        stopButton.FlatAppearance.BorderColor = Color.FromArgb(152, 79, 99);
        stopButton.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        breedCard.Controls.Add(stopButton);

        Panel aquariumCard = MakeCard("03   /   AQUARIUM");
        aquariumCard.Dock = DockStyle.Fill;
        aquariumCard.Margin = new Padding(0, 8, 0, 0);
        actions.Controls.Add(aquariumCard, 0, 1);

        Label aquariumText = new Label();
        aquariumText.Text = "Level up, then fill open slots with your highest-ranked fish.";
        aquariumText.Location = new Point(20, 58);
        aquariumText.Size = new Size(380, 28);
        aquariumText.ForeColor = Color.FromArgb(179, 202, 219);
        aquariumCard.Controls.Add(aquariumText);

        Button levelButton = MakeButton("LEVEL AQUARIUM", LevelAquarium, 170);
        levelButton.Location = new Point(20, 102);
        levelButton.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        aquariumCard.Controls.Add(levelButton);

        Button bestButton = MakeButton("PLACE BEST FISH", StockBest, 175);
        bestButton.Location = new Point(202, 102);
        bestButton.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        aquariumCard.Controls.Add(bestButton);

        Panel footer = new Panel();
        footer.Dock = DockStyle.Fill;
        footer.BackColor = Color.FromArgb(10, 25, 41);
        root.Controls.Add(footer, 0, 2);

        Label keys = new Label();
        keys.Text = "HOTKEYS     F6  BREED       F7  STOP       F8  LEVEL + PLACE       ESC  EXIT";
        keys.Dock = DockStyle.Fill;
        keys.TextAlign = ContentAlignment.MiddleCenter;
        keys.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        keys.ForeColor = Color.FromArgb(142, 171, 194);
        footer.Controls.Add(keys);

        breedTimer = new System.Windows.Forms.Timer();
        breedTimer.Interval = 380000;
        breedTimer.Tick += delegate { BreedAgain(); };
        Shown += delegate { RegisterHotKey(Handle, 1, ModNoRepeat, VkF6); RegisterHotKey(Handle, 2, ModNoRepeat, VkF7); RegisterHotKey(Handle, 3, ModNoRepeat, VkF8); RegisterHotKey(Handle, 4, ModNoRepeat, VkEscape); };
        FormClosed += delegate { StopBreeding(); UnregisterHotKey(Handle, 1); UnregisterHotKey(Handle, 2); UnregisterHotKey(Handle, 3); UnregisterHotKey(Handle, 4); };
    }

    private Panel MakeCard(string heading)
    {
        Panel card = new Panel();
        card.BackColor = Color.FromArgb(15, 35, 55);
        card.BorderStyle = BorderStyle.FixedSingle;
        Label label = new Label();
        label.Text = heading;
        label.Location = new Point(20, 18);
        label.Size = new Size(360, 24);
        label.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        label.ForeColor = Color.FromArgb(91, 202, 239);
        card.Controls.Add(label);
        return card;
    }

    private static Bitmap LoadTemplate(string name)
    {
        System.IO.Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream == null) throw new InvalidOperationException("Missing scanner template: " + name);
        Bitmap result = new Bitmap(stream);
        stream.Dispose();
        return result;
    }

    private Button MakeButton(string text, EventHandler handler, int width)
    {
        Button b = new Button();
        b.Text = text;
        b.Width = width;
        b.Height = 42;
        b.Margin = new Padding(0, 0, 10, 10);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(80, 155, 198);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 122, 166);
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(17, 74, 109);
        b.BackColor = Color.FromArgb(30, 93, 135);
        b.ForeColor = Color.White;
        b.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        b.Click += handler;
        return b;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey)
        {
            int id = m.WParam.ToInt32();
            if (id == 1) StartBreeding();
            else if (id == 2) StopBreeding();
            else if (id == 3) { LevelAquarium(); StockBest(); }
            else if (id == 4) Close();
        }
        base.WndProc(ref m);
    }

    private void ScanNow(object sender, EventArgs e) { ScanNow(); }
    private void ScanNow()
    {
        status.Text = "Scanning the desktop...";
        Application.DoEvents();
        ScanAll();
        ShowDetections();
    }

    private void ScanAll()
    {
        bool restore = Visible;
        if (restore) { Hide(); Thread.Sleep(150); }
        Rectangle bounds = SystemInformation.VirtualScreen;
        using (Bitmap screen = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(screen)) g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            lastAquarium = Find(screen, aquariumTemplate, bounds.Location);
            lastBreeding = Find(screen, breedingTemplate, bounds.Location);
            lastPicker = Find(screen, pickerTemplate, bounds.Location);
        }
        if (restore) Show();
    }

    private static Detection Find(Bitmap screen, Bitmap template, Point screenOrigin)
    {
        byte[] image = ReadPixels(screen);
        byte[] model = ReadPixels(template);
        int sw = screen.Width, sh = screen.Height, tw = template.Width, th = template.Height;
        List<int> sampleX = new List<int>();
        List<int> sampleY = new List<int>();
        List<byte> sampleB = new List<byte>();
        List<byte> sampleG = new List<byte>();
        List<byte> sampleR = new List<byte>();
        int templateStride = tw * 4;
        for (int y = 1; y < th - 1; y += 4)
        {
            for (int x = 1; x < tw - 1; x += 4)
            {
                int i = y * templateStride + x * 4;
                byte b = model[i], g = model[i + 1], r = model[i + 2];
                // Skip the flat blue fill and compare title, icons, edges, and close button.
                if (Math.Abs(r - 20) + Math.Abs(g - 60) + Math.Abs(b - 94) < 70) continue;
                sampleX.Add(x); sampleY.Add(y); sampleB.Add(b); sampleG.Add(g); sampleR.Add(r);
            }
        }
        if (sampleX.Count < 40) return null;

        double best = 0;
        int bestX = -1, bestY = -1;
        int stride = sw * 4;
        int step = 5;
        for (int y = 0; y <= sh - th; y += step)
        {
            for (int x = 0; x <= sw - tw; x += step)
            {
                double score = Score(image, stride, x, y, sampleX, sampleY, sampleB, sampleG, sampleR);
                if (score > best) { best = score; bestX = x; bestY = y; }
            }
        }
        if (bestX >= 0)
        {
            int left = Math.Max(0, bestX - step), right = Math.Min(sw - tw, bestX + step);
            int top = Math.Max(0, bestY - step), bottom = Math.Min(sh - th, bestY + step);
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                {
                    double score = Score(image, stride, x, y, sampleX, sampleY, sampleB, sampleG, sampleR);
                    if (score > best) { best = score; bestX = x; bestY = y; }
                }
        }
        if (best < 0.82 || bestX < 0) return null;
        return new Detection(new Point(screenOrigin.X + bestX, screenOrigin.Y + bestY), tw, th, best);
    }

    private static double Score(byte[] image, int stride, int x, int y, List<int> sampleX, List<int> sampleY, List<byte> sampleB, List<byte> sampleG, List<byte> sampleR)
    {
        int matches = 0;
        int baseIndex = y * stride + x * 4;
        for (int s = 0; s < sampleX.Count; s++)
        {
            int i = baseIndex + sampleY[s] * stride + sampleX[s] * 4;
            int diff = Math.Abs(image[i] - sampleB[s]) + Math.Abs(image[i + 1] - sampleG[s]) + Math.Abs(image[i + 2] - sampleR[s]);
            if (diff <= 115) matches++;
        }
        return (double)matches / sampleX.Count;
    }

    private static byte[] ReadPixels(Bitmap bitmap)
    {
        using (Bitmap converted = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(converted)) g.DrawImageUnscaled(bitmap, 0, 0);
            Rectangle rect = new Rectangle(0, 0, converted.Width, converted.Height);
            BitmapData data = converted.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] result = new byte[Math.Abs(data.Stride) * converted.Height];
            Marshal.Copy(data.Scan0, result, 0, result.Length);
            converted.UnlockBits(data);
            return result;
        }
    }

    private void ShowDetections()
    {
        List<string> found = new List<string>();
        if (lastAquarium != null) found.Add("Aquarium " + Format(lastAquarium));
        if (lastBreeding != null) found.Add("Breeding " + Format(lastBreeding));
        if (lastPicker != null) found.Add("Fish picker " + Format(lastPicker));
        if (found.Count == 0)
        {
            status.Text = "GAME NOT FOUND";
            status.ForeColor = Color.FromArgb(255, 170, 125);
            detail.Text = "Make PC FISH visible, then scan again.\r\nThe scanner searches all visible monitors.";
        }
        else
        {
            status.Text = found.Count == 1 ? "PC FISH FOUND" : "PC FISH PANELS FOUND";
            status.ForeColor = Color.FromArgb(110, 228, 185);
            detail.Text = String.Join("\r\n", found.ToArray());
        }
    }

    private static string Format(Detection d)
    { return "at " + d.Location.X + ", " + d.Location.Y + "  (" + Math.Round(d.Confidence * 100) + "% match)"; }

    private void StartBreeding()
    {
        if (autoBreeding) return;
        autoBreeding = true;
        bool ok = BreedCycle();
        if (ok)
        {
            breedTimer.Start();
            ShowDetections();
            status.Text = "AUTO BREED RUNNING";
            detail.Text = "Best available pair selected. Next attempt in 6m20s.";
        }
        else
        {
            autoBreeding = false;
            breedTimer.Stop();
            ShowDetections();
        }
    }

    private void BreedAgain()
    {
        if (!autoBreeding) return;
        ScanAll();
        if (lastBreeding == null)
        {
            status.Text = "Auto-breed paused: open the breeding panel, then scan again.";
            breedTimer.Stop();
            autoBreeding = false;
            ShowDetections();
            return;
        }
        Hide();
        ClickAt(lastBreeding.Location.X + 198, lastBreeding.Location.Y + 453);
        Show();
        status.Text = "BREED CLICKED";
        detail.Text = "Next attempt in 6m20s. Keep PC FISH visible.";
    }

    private bool BreedCycle()
    {
        ScanAll();
        if (lastBreeding == null && lastAquarium != null)
        {
            Hide();
            ClickAt(lastAquarium.Location.X + 164, lastAquarium.Location.Y + 516);
            Thread.Sleep(900);
            Show();
            ScanAll();
        }
        if (lastBreeding == null)
        {
            status.Text = "Breeding panel not found. Open it in PC FISH and scan again.";
            ShowDetections();
            return false;
        }

        Hide();
        ClickAt(lastBreeding.Location.X + 102, lastBreeding.Location.Y + 142);
        Thread.Sleep(650);
        ScanAll();
        if (lastPicker == null) { Show(); status.Text = "Fish picker not detected; stopped before selecting."; return false; }
        ClickAt(lastPicker.Location.X + 154, lastPicker.Location.Y + 133);
        Thread.Sleep(650);
        ScanAll();
        if (lastBreeding == null) { Show(); status.Text = "Breeding panel lost during scan."; return false; }
        ClickAt(lastBreeding.Location.X + 293, lastBreeding.Location.Y + 142);
        Thread.Sleep(650);
        ScanAll();
        if (lastPicker == null) { Show(); status.Text = "Second fish picker not detected."; return false; }
        ClickAt(lastPicker.Location.X + 244, lastPicker.Location.Y + 133);
        Thread.Sleep(650);
        ScanAll();
        if (lastBreeding == null) { Show(); status.Text = "Breeding panel lost before Breed click."; return false; }
        ClickAt(lastBreeding.Location.X + 198, lastBreeding.Location.Y + 453);
        Show();
        return true;
    }

    private void StopBreeding()
    {
        autoBreeding = false;
        breedTimer.Stop();
        status.Text = "Auto-breed stopped.";
    }

    private void LevelAquarium(object sender, EventArgs e) { LevelAquarium(); }
    private void LevelAquarium()
    {
        ScanAll();
        if (lastAquarium == null) { ShowDetections(); return; }
        Hide();
        ClickAt(lastAquarium.Location.X + 327, lastAquarium.Location.Y + 91);
        Show();
        ShowDetections();
        detail.Text = "Aquarium level-up clicked.\r\nIf EXP is short, the game may not level.";
    }

    private void StockBest(object sender, EventArgs e) { StockBest(); }
    private void StockBest()
    {
        ScanAll();
        if (lastAquarium == null) { status.Text = "Aquarium panel not found. Open it, then scan."; ShowDetections(); return; }
        Hide();
        HashSet<int> usedCards = new HashSet<int>();
        int placed = 0;
        int[] slotOffsets = new int[] { 150, 242 };
        for (int i = 0; i < slotOffsets.Length; i++)
        {
            ScanAll();
            if (lastAquarium == null) break;
            ClickAt(lastAquarium.Location.X + slotOffsets[i], lastAquarium.Location.Y + 293);
            Thread.Sleep(700);
            ScanAll();
            if (lastPicker == null) break;
            FishChoice choice = FindBestFishCard(lastPicker, usedCards);
            if (choice == null) break;
            ClickAt(choice.ClickPoint.X, choice.ClickPoint.Y);
            usedCards.Add(choice.Index);
            placed++;
            Thread.Sleep(700);
        }
        Show();
        status.Text = placed > 0
            ? "Placed " + placed + " best available fish by rarity (Common before Basic)."
            : "No owned fish was recognized in the picker; nothing was placed.";
        ShowDetections();
        if (placed > 0) detail.Text = "Placed " + placed + " highest-rarity fish found in your collection.";
    }

    private FishChoice FindBestFishCard(Detection picker, HashSet<int> excluded)
    {
        Rectangle bounds = SystemInformation.VirtualScreen;
        using (Bitmap screen = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(screen)) g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            FishChoice best = null;
            int cardCenterOffset = 56;
            int rowStride = 96;
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    int index = row * 3 + col;
                    if (excluded.Contains(index)) continue;
                    int centerX = picker.Location.X - bounds.Left + cardCenterOffset + col * 94;
                    int labelY = picker.Location.Y - bounds.Top + 147 + row * rowStride;
                    int basicX = centerX - basicLabelTemplate.Width / 2;
                    int commonX = centerX - commonLabelTemplate.Width / 2;
                    bool common = MatchesAt(screen, commonLabelTemplate, commonX, labelY);
                    bool basic = !common && MatchesAt(screen, basicLabelTemplate, basicX, labelY);
                    int rank = common ? 2 : (basic ? 1 : 0);
                    if (rank == 0) continue;
                    if (best == null || rank > best.Rank)
                    {
                        int clickX = picker.Location.X + cardCenterOffset + col * 94;
                        int clickY = picker.Location.Y + 133 + row * rowStride;
                        best = new FishChoice(index, rank, new Point(clickX, clickY));
                    }
                }
            }
            return best;
        }
    }

    private static bool MatchesAt(Bitmap screen, Bitmap template, int x, int y)
    {
        if (x < 0 || y < 0 || x + template.Width > screen.Width || y + template.Height > screen.Height) return false;
        int tested = 0, matched = 0;
        for (int py = 0; py < template.Height; py += 2)
        {
            for (int px = 0; px < template.Width; px += 2)
            {
                Color a = template.GetPixel(px, py);
                Color b = screen.GetPixel(x + px, y + py);
                int diff = Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                if (diff <= 120) matched++;
                tested++;
            }
        }
        return tested > 0 && (double)matched / tested >= 0.68;
    }

    private static void ClickAt(int x, int y)
    {
        SetCursorPos(x, y);
        Thread.Sleep(70);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new PcFishScannerApp());
    }
}
