// BacchusOverlay⁠​‌‌‌​​‌‌​‌‌​‌​​​​‌‌​‌​​‌​‌‌‌​​‌​​‌‌​​​​‌​‌‌​‌​​​​‌‌​​​​‌​‌‌‌​‌​​​‌‌​‌‌‌‌⁠ —— 酒鬼女神的酒诡 悬浮窗（设定集风格版）
// 圆形图标按钮：F8 显示/隐藏，按住拖动，单击打开/收起面板。
// 面板分三页：酒杯 / 酒诡卡 / 数值。通过同目录 cmd.txt 给游戏内插件发命令，读取 state.txt / lists.txt / result.txt。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BacchusOverlay
{
    static class Program
    {
        static readonly byte[] Sig = { 0x5A, 0xC3, 0x17, 0xE9, 0x42, 0x9D, 0x09, 0xD4, 0xAE, 0x8C, 0x76, 0x42, 0x2A, 0x00, 0xF4, 0xF0 };
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            GC.KeepAlive(Sig);
            // 自检：把三页面板和图标画成图片（不显示窗口）
            if (args.Length >= 2 && args[0] == "--snapshot")
            {
                try { SetProcessDPIAware(); } catch { }
                Data.Init();
                Data.Poll();
                Data.State = Data.SampleState();
                var p = new PanelForm(null);
                // 梵诡页的示例数据
                Data.Fams = new List<FamInfo>();
                for (int i = 1; i <= 19; i++)
                    Data.Fams.Add(new FamInfo { Id = 900 + i, Name = "示例梵诡 " + i, Desc = "这里显示鼠标所指梵诡的完整说明文字。" });
                Data.State.FamActive.Add(new FamInfo { Id = 903, Name = "示例梵诡 3" });
                Data.State.FamGauge = 2; Data.State.FamGaugeMax = 3;
                p.SetFamSelection(901, 905); p.SetFamFocus(905);
                // 酒诡页悬停说明的示例数据
                if (Data.Tricks.Count > 3 && Data.Tricks[3].Descs.Count == 0)
                {
                    Data.Tricks[3].Descs[1] = "示例：1 级的效果说明，文字较长时会自动换行显示。";
                    Data.Tricks[3].Descs[2] = "示例：2 级的效果说明。";
                    Data.Tricks[3].Descs[3] = "示例：3 级的效果说明。";
                    Data.Tricks[3].Descs[4] = "示例：MAX 的效果说明。";
                    Data.TrickMaxRank = 4;
                }
                // panel_0 酒杯 / panel_1 酒诡卡 / panel_2 梵诡 / panel_3 数值
                for (int i = 0; i < 4; i++)
                {
                    p.SetTab(i); p.SetHover(i == 0 ? "drink40" : (i == 1 && Data.Tricks.Count > 3 ? "card" + Data.Tricks[3].Id : null));
                    using (var bmp = new Bitmap(p.Width, p.Height))
                    {
                        p.DrawToBitmap(bmp, new Rectangle(0, 0, p.Width, p.Height));
                        bmp.Save(Path.Combine(args[1], "panel_" + i + ".png"));
                    }
                }
                p.SetTab(1); p.SetDeleteMode(true);
                using (var bmp = new Bitmap(p.Width, p.Height))
                {
                    p.DrawToBitmap(bmp, new Rectangle(0, 0, p.Width, p.Height));
                    bmp.Save(Path.Combine(args[1], "panel_del.png"));
                }
                p.SetDeleteMode(false);
                Data.State = Data.SamplePrepState();
                p.SetTab(0);
                using (var bmp = new Bitmap(p.Width, p.Height))
                {
                    p.DrawToBitmap(bmp, new Rectangle(0, 0, p.Width, p.Height));
                    bmp.Save(Path.Combine(args[1], "panel_prep.png"));
                }
                using (var icon = ButtonForm.BuildIcon(120, 2f, true)) icon.Save(Path.Combine(args[1], "button.png"));
                return;
            }

            bool created;
            using (var mutex = new Mutex(true, "BacchusOverlay_SingleInstance", out created))
            {
                if (!created) return;
                try { SetProcessDPIAware(); } catch { }
                // 出错只记日志，不弹对话框打扰游戏
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { LogError(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e) { LogError(e.ExceptionObject as Exception); };
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Data.Init();
                Application.Run(new ButtonForm());
            }
        }

        public static void LogError(Exception ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "overlay_error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + (ex != null ? ex.ToString() : "unknown") + "\r\n\r\n", new UTF8Encoding(false));
            }
            catch { }
        }

        // 屏幕缩放比例（不依赖窗口句柄，避免窗口还没准备好就被创建）
        public static float Scale()
        {
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
            catch { return 1f; }
        }
    }

    // ===================================================================== 配色
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(28, 16, 34);
        public static readonly Color BgDeep = Color.FromArgb(20, 11, 24);
        public static readonly Color Slot = Color.FromArgb(42, 22, 49);
        public static readonly Color SlotHover = Color.FromArgb(58, 30, 66);
        public static readonly Color Line = Color.FromArgb(92, 42, 72);
        public static readonly Color Gold = Color.FromArgb(200, 160, 100);
        public static readonly Color GoldText = Color.FromArgb(240, 205, 145);
        public static readonly Color Pink = Color.FromArgb(255, 79, 163);
        public static readonly Color Crimson = Color.FromArgb(122, 20, 48);
        public static readonly Color CrimsonHover = Color.FromArgb(150, 30, 62);
        public static readonly Color Violet = Color.FromArgb(163, 59, 214);
        public static readonly Color Text = Color.FromArgb(243, 230, 238);
        public static readonly Color Muted = Color.FromArgb(185, 150, 175);
        public static readonly Color Chip = Color.FromArgb(58, 27, 63);
        public static readonly Color Green = Color.FromArgb(61, 220, 132);
        // 游戏计分板的两根管子：左边梵·醺儿（粉），右边玩家（青绿）
        public static readonly Color FamBar = Color.FromArgb(228, 58, 156);
        public static readonly Color FamBarLight = Color.FromArgb(246, 176, 214);
        public static readonly Color YouBar = Color.FromArgb(38, 196, 156);
        public static readonly Color YouBarLight = Color.FromArgb(168, 238, 218);
        public const string FontName = "Microsoft YaHei UI";
    }

    // ===================================================================== 数据与通信
    class DrinkInfo { public int Id; public string Name; public int Alcohol; }
    class TrickInfo { public int Id; public string Name; public SortedDictionary<int, string> Descs = new SortedDictionary<int, string>(); }
    class HandCard { public int Index; public int Id; public string Name; }
    class FamInfo { public int Id; public string Name; public string Desc = ""; }
    class GlassInfo { public int Pos; public int DrinkId; public string Name; public int Alcohol; public bool Opened; public string Sel = "-"; }

    class GameState
    {
        public bool InMatch, AutoFlip, TrickFree;
        public int TrickRank;
        public int Coin = -1, PlayerAlc, PlayerMax, EnemyAlc, EnemyMax, Added, FamPick;
        public string Double = "none";
        public List<GlassInfo> Prep = new List<GlassInfo>();
        public List<HandCard> Hand = new List<HandCard>();
        public List<FamInfo> FamActive = new List<FamInfo>();
        public int FamGauge = -1, FamGaugeMax = 3;
        public bool HasPlayer, HasEnemy;
        public Dictionary<int, GlassInfo> Glasses = new Dictionary<int, GlassInfo>();
    }

    static class Data
    {
        public const string GameProcess = "PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping";
        public static string Dir;
        public static GameState State = new GameState();
        public static string StateRaw = "";
        public static List<DrinkInfo> Drinks = new List<DrinkInfo>();
        public static List<TrickInfo> Tricks = new List<TrickInfo>();
        public static List<FamInfo> Fams = new List<FamInfo>();
        public static int TrickMaxRank = 4;
        // 鼠标停在卡上显示效果说明（存在 overlay_settings.txt，跨次保留）
        public static bool ShowTrickDesc = true;
        static string OverlaySettingsFile { get { return Path.Combine(Dir, "overlay_settings.txt"); } }
        public static void LoadOverlaySettings()
        {
            try { if (File.Exists(OverlaySettingsFile)) ShowTrickDesc = !File.ReadAllText(OverlaySettingsFile).Contains("trickdesc=0"); } catch { }
        }
        public static void SaveOverlaySettings()
        {
            try { File.WriteAllText(OverlaySettingsFile, "trickdesc=" + (ShowTrickDesc ? "1" : "0") + "\n"); } catch { }
        }
        public static Image Icon;
        public static Dictionary<int, Image> DrinkImages = new Dictionary<int, Image>();
        public static Dictionary<string, Image> CardImages = new Dictionary<string, Image>();
        static DateTime listsTime = DateTime.MinValue;
        static string lastResultSeq;

        public static void Init()
        {
            Dir = AppDomain.CurrentDomain.BaseDirectory;
            LoadOverlaySettings();
            string a = Path.Combine(Dir, "assets");
            Icon = LoadImage(Path.Combine(a, "icon.png"), false);
            foreach (int id in new[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120 })
            {
                var img = LoadImage(Path.Combine(a, "drink_" + id + ".png"), true);
                if (img != null) DrinkImages[id] = img;
            }
            foreach (var k in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "liver", "drunk" })
            {
                var img = LoadImage(Path.Combine(a, "card_" + k + ".png"), false);
                if (img != null) CardImages[k] = img;
            }
        }

        public static Image CardImage(int id)
        {
            string key = id >= 200 ? "drunk" : id >= 100 ? "liver" : id.ToString();
            Image img;
            return CardImages.TryGetValue(key, out img) ? img : null;
        }

        public static Image DrinkImage(int id)
        {
            Image img;
            return DrinkImages.TryGetValue(id, out img) ? img : null;
        }

        // 读图；crop=true 时裁掉四周透明区域（酒瓶图留白很多）
        static Image LoadImage(string path, bool crop)
        {
            try
            {
                if (!File.Exists(path)) return null;
                Bitmap src;
                using (var fs = File.OpenRead(path)) src = new Bitmap(fs);
                if (!crop) return src;
                var rect = AlphaBounds(src);
                var bmp = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp)) g.DrawImage(src, new Rectangle(0, 0, rect.Width, rect.Height), rect, GraphicsUnit.Pixel);
                src.Dispose();
                // 缩小到合适大小，绘制更快
                int h = Math.Min(bmp.Height, 240);
                int w = Math.Max(1, bmp.Width * h / bmp.Height);
                var small = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(bmp, 0, 0, w, h);
                }
                bmp.Dispose();
                return small;
            }
            catch { return null; }
        }

        static Rectangle AlphaBounds(Bitmap b)
        {
            var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int minX = b.Width, minY = b.Height, maxX = -1, maxY = -1;
            var row = new byte[data.Stride];
            for (int y = 0; y < b.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, data.Stride);
                for (int x = 0; x < b.Width; x++)
                {
                    if (row[x * 4 + 3] > 16)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            b.UnlockBits(data);
            if (maxX < 0) return new Rectangle(0, 0, b.Width, b.Height);
            return new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        public static void Send(string command)
        {
            try { File.AppendAllText(Path.Combine(Dir, "cmd.txt"), command + "\n", new UTF8Encoding(false)); }
            catch (Exception ex) { Toast.Show("发送命令失败：" + ex.Message); }
        }

        static string ReadShared(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs, new UTF8Encoding(false)))
                    return sr.ReadToEnd();
            }
            catch { return null; }
        }

        // 返回 true 表示有变化，需要重绘
        public static bool Poll()
        {
            bool changed = false;
            var st = ReadShared(Path.Combine(Dir, "state.txt"));
            if (st != null && st != StateRaw) { StateRaw = st; State = ParseState(st); changed = true; }

            var lp = Path.Combine(Dir, "lists.txt");
            try
            {
                if (File.Exists(lp))
                {
                    var t = File.GetLastWriteTimeUtc(lp);
                    if (t != listsTime)
                    {
                        var text = ReadShared(lp);
                        if (text != null) { ParseLists(text); listsTime = t; changed = true; }
                    }
                }
            }
            catch { }

            var res = ReadShared(Path.Combine(Dir, "result.txt"));
            if (res != null)
            {
                int nl = res.IndexOf('\n');
                string seq = nl >= 0 ? res.Substring(0, nl).Trim() : res.Trim();
                if (lastResultSeq == null) lastResultSeq = seq;
                else if (seq != lastResultSeq)
                {
                    lastResultSeq = seq;
                    string body = nl >= 0 ? res.Substring(nl + 1).Trim() : "";
                    if (body.Length > 0) Toast.Show(body);
                }
            }
            return changed;
        }

        static GameState ParseState(string text)
        {
            var s = new GameState();
            foreach (var raw in text.Split('\n'))
            {
                var p = raw.Trim('\r').Split('|');
                if (p.Length < 2) continue;
                int a;
                switch (p[0])
                {
                    case "match": s.InMatch = p[1] == "1"; break;
                    case "flip": s.AutoFlip = p[1] == "1"; break;
                    case "trick":
                        s.TrickFree = p[1] == "1";
                        if (p.Length >= 3) int.TryParse(p[2], out s.TrickRank);
                        break;
                    case "coin": if (int.TryParse(p[1], out a)) s.Coin = a; break;
                    case "added": int.TryParse(p[1], out s.Added); break;
                    case "player":
                        if (p.Length >= 3) { s.HasPlayer = true; int.TryParse(p[1], out s.PlayerAlc); int.TryParse(p[2], out s.PlayerMax); }
                        break;
                    case "enemy":
                        if (p.Length >= 3) { s.HasEnemy = true; int.TryParse(p[1], out s.EnemyAlc); int.TryParse(p[2], out s.EnemyMax); }
                        break;
                    case "glass":
                        if (p.Length >= 6)
                        {
                            var g = new GlassInfo();
                            int.TryParse(p[1], out g.Pos);
                            int.TryParse(p[2], out g.DrinkId);
                            g.Name = p[3];
                            int.TryParse(p[4], out g.Alcohol);
                            g.Opened = p[5] == "1";
                            if (p.Length >= 7) g.Sel = p[6];
                            s.Glasses[g.Pos] = g;
                        }
                        break;
                    case "prep":
                        if (p.Length >= 5)
                        {
                            var g = new GlassInfo();
                            int.TryParse(p[1], out g.Pos);
                            int.TryParse(p[2], out g.DrinkId);
                            g.Name = p[3];
                            int.TryParse(p[4], out g.Alcohol);
                            s.Prep.Add(g);
                        }
                        break;
                    case "hand":
                        if (p.Length >= 4)
                        {
                            var h = new HandCard { Name = p[3] };
                            int.TryParse(p[1], out h.Index);
                            int.TryParse(p[2], out h.Id);
                            s.Hand.Add(h);
                        }
                        break;
                    case "famgauge":
                        if (p.Length >= 3) { int.TryParse(p[1], out s.FamGauge); int.TryParse(p[2], out s.FamGaugeMax); }
                        break;
                    case "famactive":
                        if (p.Length >= 3)
                        {
                            var f = new FamInfo { Name = p[2] };
                            int.TryParse(p[1], out f.Id);
                            s.FamActive.Add(f);
                        }
                        break;
                    case "fampick": int.TryParse(p[1], out s.FamPick); break;
                    case "double": s.Double = p[1]; break;
                }
            }
            return s;
        }

        static void ParseLists(string text)
        {
            var d = new List<DrinkInfo>();
            var t = new List<TrickInfo>();
            var fm = new List<FamInfo>();
            int maxRank = 0;
            foreach (var raw in text.Split('\n'))
            {
                var p = raw.Trim('\r').Split('|');
                if (p[0] == "D" && p.Length >= 4)
                {
                    var x = new DrinkInfo { Name = p[2] };
                    int.TryParse(p[1], out x.Id);
                    int.TryParse(p[3], out x.Alcohol);
                    d.Add(x);
                }
                else if (p[0] == "T" && p.Length >= 3)
                {
                    var x = new TrickInfo { Name = p[2] };
                    int.TryParse(p[1], out x.Id);
                    t.Add(x);
                }
                else if (p[0] == "TD" && p.Length >= 4 && t.Count > 0)
                {
                    int id, rk;
                    if (int.TryParse(p[1], out id) && int.TryParse(p[2], out rk) && t[t.Count - 1].Id == id)
                    {
                        t[t.Count - 1].Descs[rk] = p[3];
                        if (t[t.Count - 1].Descs.Count > maxRank) maxRank = t[t.Count - 1].Descs.Count;
                    }
                }
                else if (p[0] == "F" && p.Length >= 3 && !p[2].Contains("MISSING"))
                {
                    var x = new FamInfo { Name = p[2], Desc = p.Length >= 4 ? p[3] : "" };
                    int.TryParse(p[1], out x.Id);
                    fm.Add(x);
                }
            }
            Drinks = d;
            Tricks = t;
            Fams = fm;
            TrickMaxRank = Math.Max(maxRank, 4);   // 游戏里是 Lv1 / Lv2 / Lv3 / MAX 四级
        }

        public static GameState SampleState()
        {
            return ParseState("match|1\nflip|1\ntrick|1|99\ncoin|999\nplayer|14|26\nenemy|9|18\nglass|1|20|地狱龙舌兰|5|1|p\nglass|2|30|水|-3|0|-\nglass|3|110|别西卜波本|5|1|-\nadded|2\nfampick|2\ndouble|enemy\nhand|1|1|查验\nhand|2|7|兴奋剂\nhand|3|102|恶魔之肝 Lv. 2\nhand|4|4|恶魔的祝福\n");
        }

        public static GameState SamplePrepState()
        {
            return ParseState("match|1\nflip|0\ncoin|999\nplayer|14|26\nenemy|9|18\nprep|1|110|别西卜波本|5\nprep|2|10|地狱味美思|1\nprep|3|50|路西法苦艾酒|1\nadded|0\nfampick|0\ndouble|none\n");
        }

        public static DrinkInfo FindDrink(int id)
        {
            foreach (var d in Drinks) if (d.Id == id) return d;
            return null;
        }

        public static IntPtr GameWindow()
        {
            try
            {
                var ps = Process.GetProcessesByName(GameProcess);
                if (ps.Length > 0) return ps[0].MainWindowHandle;
            }
            catch { }
            return IntPtr.Zero;
        }
    }

    // ===================================================================== 绘图工具
    static class Draw
    {
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            using (var p = Round(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(s, f, b, r, sf);
        }

        // 按比例把图放进框里（居中）
        public static void ImageFit(Graphics g, Image img, RectangleF box, bool pixelArt)
        {
            if (img == null) return;
            float s = Math.Min(box.Width / img.Width, box.Height / img.Height);
            float w = img.Width * s, h = img.Height * s;
            var old = g.InterpolationMode;
            g.InterpolationMode = pixelArt ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
            g.InterpolationMode = old;
        }
    }

    // ===================================================================== 不抢焦点的置顶窗口
    class NoActivateForm : Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 /*NOACTIVATE*/ | 0x00000080 /*TOOLWINDOW*/ | 0x00000008 /*TOPMOST*/;
                return cp;
            }
        }
    }

    // ===================================================================== 结果提示
    class Toast : NoActivateForm
    {
        static Toast instance;
        static Func<Point> anchorProvider;
        string text = "";
        readonly System.Windows.Forms.Timer hideTimer = new System.Windows.Forms.Timer();
        readonly Font font;
        readonly float s;

        public static void Setup(Func<Point> anchor) { anchorProvider = anchor; }

        public static void Show(string msg)
        {
            if (instance == null || instance.IsDisposed) instance = new Toast();
            instance.ShowText(msg);
        }

        Toast()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.BgDeep;
            DoubleBuffered = true;
            s = Program.Scale();
            font = new Font(Theme.FontName, 10f);
            hideTimer.Tick += delegate { hideTimer.Stop(); Hide(); };
        }

        void ShowText(string msg)
        {
            text = msg;
            using (var g = CreateGraphics())
            {
                var sz = g.MeasureString(text, font, (int)(380 * s));
                Size = new Size((int)(sz.Width + 28 * s), (int)(sz.Height + 20 * s));
            }
            using (var p = Draw.Round(new RectangleF(0, 0, Width, Height), 10 * s)) Region = new Region(p);
            var a = anchorProvider != null ? anchorProvider() : Cursor.Position;
            var scr = Screen.FromPoint(a).WorkingArea;
            int x = Math.Max(scr.Left + 4, Math.Min(a.X - Width / 2, scr.Right - Width - 4));
            int y = Math.Max(scr.Top + 4, Math.Min(a.Y, scr.Bottom - Height - 4));
            Location = new Point(x, y);
            Invalidate();
            if (!Visible) base.Show();
            hideTimer.Stop();
            hideTimer.Interval = 3200;
            hideTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Draw.Stroke(g, new RectangleF(1, 1, Width - 2, Height - 2), 9 * s, Theme.Gold, 1.5f * s);
            Draw.Text(g, text, font, Theme.Text, new RectangleF(14 * s, 10 * s, Width - 28 * s, Height - 20 * s), StringAlignment.Near, StringAlignment.Center);
        }
    }

    // ===================================================================== 圆形图标按钮（逐像素透明）
    class ButtonForm : NoActivateForm
    {
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SZ { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PT dst, ref SZ size, IntPtr hdcSrc, ref PT src, int key, ref BLEND blend, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        const int HotkeyId = 1;
        readonly float s;
        readonly int size;
        readonly PanelForm panel;
        readonly System.Windows.Forms.Timer pollTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer watchTimer = new System.Windows.Forms.Timer();
        bool hover, panelWasOpen, everSawGame, lastFlip;
        int missing;
        DateTime start = DateTime.Now;
        Point downPoint, downLoc;
        bool mouseDown, dragging;

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x00080000 /*LAYERED*/; return cp; }
        }

        public ButtonForm()
        {
            s = Program.Scale();
            size = (int)(60 * s);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(size, size);
            Text = "BacchusOverlay";
            Location = LoadPosition();

            panel = new PanelForm(this);
            Toast.Setup(delegate
            {
                if (panel.Visible) return new Point(panel.Left + panel.Width / 2, panel.Bottom + (int)(8 * s));
                return new Point(Left + Width / 2, Bottom + (int)(8 * s));
            });

            MouseDown += delegate(object o, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                mouseDown = true; dragging = false; downPoint = Cursor.Position; downLoc = Location;
            };
            MouseMove += delegate
            {
                if (!hover) { hover = true; Render(); }
                if (!mouseDown) return;
                var p = Cursor.Position;
                int dx = p.X - downPoint.X, dy = p.Y - downPoint.Y;
                if (!dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)) dragging = true;
                if (dragging) { Location = new Point(downLoc.X + dx, downLoc.Y + dy); if (panel.Visible) panel.PlaceNear(this); }
            };
            MouseLeave += delegate { hover = false; Render(); };
            MouseUp += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) { TogglePanel(); return; }
                if (!mouseDown) return;
                mouseDown = false;
                if (dragging) { dragging = false; SavePosition(); return; }
                TogglePanel();
            };

            pollTimer.Interval = 300;
            pollTimer.Tick += delegate
            {
                if (Data.Poll())
                {
                    if (panel.Visible) panel.Invalidate();
                    if (lastFlip != Data.State.AutoFlip) { lastFlip = Data.State.AutoFlip; Render(); }
                }
            };
            pollTimer.Start();

            watchTimer.Interval = 2000;
            watchTimer.Tick += delegate { Watch(); };
            watchTimer.Start();
        }

        void TogglePanel()
        {
            if (panel.Visible) panel.Hide();
            else
            {
                if (Data.Drinks.Count == 0 || Data.Tricks.Count == 0 || (Data.State.InMatch && Data.Fams.Count == 0)) Data.Send("bt_export");
                panel.PlaceNear(this);
                panel.Show();
                panel.Invalidate();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Render();
            if (!RegisterHotKey(Handle, HotkeyId, 0, 0x77 /*F8*/))
                Toast.Show("F8 被别的程序占用了，只能用面板右上角的按钮隐藏");
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            UnregisterHotKey(Handle, HotkeyId);
            SavePosition();
            base.OnFormClosed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && m.WParam.ToInt32() == HotkeyId) { ToggleAll(); return; }
            base.WndProc(ref m);
        }

        public void ToggleAll()
        {
            if (Visible)
            {
                panelWasOpen = panel.Visible;
                panel.Hide();
                Hide();
            }
            else
            {
                Show();
                Render();
                KeepOnTop(Handle);
                if (panelWasOpen) { panel.PlaceNear(this); panel.Show(); }
            }
        }

        public static void KeepOnTop(IntPtr h)
        {
            SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        void Watch()
        {
            if (Visible) KeepOnTop(Handle);
            if (panel.Visible) KeepOnTop(panel.Handle);
            bool running = Process.GetProcessesByName(Data.GameProcess).Length > 0;
            if (running) { everSawGame = true; missing = 0; return; }
            missing++;
            if ((everSawGame && missing >= 3) || (!everSawGame && (DateTime.Now - start).TotalSeconds > 120)) Close();
        }

        // 画图标并用 UpdateLayeredWindow 显示（边缘平滑透明）
        void Render()
        {
            if (!IsHandleCreated || size <= 0) return;
            using (var bmp = BuildIcon(size, s, hover))
            {
                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                IntPtr old = SelectObject(memDc, hBmp);
                var sz = new SZ { W = size, H = size };
                var src = new PT { X = 0, Y = 0 };
                var dst = new PT { X = Left, Y = Top };
                var blend = new BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref sz, memDc, ref src, 0, ref blend, 2);
                SelectObject(memDc, old);
                DeleteObject(hBmp);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        public static Bitmap BuildIcon(int size, float s, bool hover)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float pad = 2 * s;
                    var outer = new RectangleF(pad, pad, size - 2 * pad, size - 2 * pad);
                    using (var b = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillEllipse(b, outer.X + s, outer.Y + 2 * s, outer.Width, outer.Height);
                    using (var b = new SolidBrush(Color.FromArgb(36, 26, 51))) g.FillEllipse(b, outer);
                    var inner = RectangleF.Inflate(outer, -5 * s, -5 * s);
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(inner);
                        g.SetClip(path);
                        if (Data.Icon != null)
                        {
                            g.InterpolationMode = InterpolationMode.NearestNeighbor;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            var r = RectangleF.Inflate(inner, 2 * s, 2 * s);
                            g.DrawImage(Data.Icon, r);
                        }
                        g.ResetClip();
                    }
                    using (var pen = new Pen(hover ? Theme.GoldText : Theme.Gold, 3f * s)) g.DrawEllipse(pen, RectangleF.Inflate(outer, -1.5f * s, -1.5f * s));
                    using (var pen = new Pen(Color.FromArgb(120, 20, 40), 1.5f * s)) g.DrawEllipse(pen, RectangleF.Inflate(outer, -4f * s, -4f * s));
                    if (Data.State.AutoFlip)
                    {
                        float d = 14 * s;
                        var dot = new RectangleF(size - d - 2 * s, 2 * s, d, d);
                        using (var b = new SolidBrush(Theme.Green)) g.FillEllipse(b, dot);
                        using (var pen = new Pen(Theme.Bg, 2f * s)) g.DrawEllipse(pen, dot);
                    }
                }
            }
            return bmp;
        }

        Point LoadPosition()
        {
            try
            {
                var parts = File.ReadAllText(Path.Combine(Data.Dir, "overlay_pos.txt")).Split(',');
                var p = new Point(int.Parse(parts[0]), int.Parse(parts[1]));
                foreach (var scr in Screen.AllScreens) if (scr.WorkingArea.Contains(p)) return p;
            }
            catch { }
            var wa = Screen.PrimaryScreen.WorkingArea;
            return new Point(wa.Right - size - (int)(40 * s), wa.Top + (int)(160 * s));
        }

        void SavePosition()
        {
            try { File.WriteAllText(Path.Combine(Data.Dir, "overlay_pos.txt"), Left + "," + Top); } catch { }
        }

        public void CloseProgram()
        {
            var r = MessageBox.Show("确定要关闭悬浮窗程序吗？\n\n只想收起面板：再点一下图标\n只想暂时藏起来：按 F8\n\n关闭后要重启游戏（或双击 BacchusOverlay.exe）才会再出现。",
                "酒诡助手", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2, MessageBoxOptions.DefaultDesktopOnly);
            if (r == DialogResult.Yes) Close();
        }
    }

    // ===================================================================== 面板
    class PanelForm : NoActivateForm
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int idx, int val);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        class Hit { public RectangleF R; public string Key; public Action Click; public bool Repeat; }

        readonly ButtonForm owner;
        readonly float s;
        readonly Font fTitle, fBody, fSmall, fTiny, fBig, fBold;
        readonly List<Hit> hits = new List<Hit>();
        readonly System.Windows.Forms.Timer repeatTimer = new System.Windows.Forms.Timer();
        readonly TextBox editor = new TextBox();
        Action<int> editCommit;
        string hoverKey, pressKey;
        Hit pressHit;

        int tab;                 // 0 酒杯 1 酒诡 2 梵诡 3 数值
        int selGlass = 2;        // 1~3
        int selDrink = -1;       // 选中的酒 ID
        int pendingAlc;          // 换杯的度数
        bool cardDeleteMode;     // 酒诡卡页：删卡模式
        List<int> famSel = new List<int>();   // 梵诡页：选中要生效的梵诡（最多 2 个）
        int famFocus = -1;       // 梵诡页：最后点过的梵诡（说明框显示它）
        int customCoin = 100;

        const int W = 460, H = 616;

        public PanelForm(ButtonForm owner)
        {
            this.owner = owner;
            s = Program.Scale();
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            Size = new Size((int)(W * s), (int)(H * s));
            using (var p = Draw.Round(new RectangleF(0, 0, Width, Height), 14 * s)) Region = new Region(p);

            fTitle = new Font(Theme.FontName, 13f, FontStyle.Bold);
            fBold = new Font(Theme.FontName, 9.5f, FontStyle.Bold);
            fBody = new Font(Theme.FontName, 9.5f);
            fSmall = new Font(Theme.FontName, 8.5f);
            fTiny = new Font(Theme.FontName, 7.5f);
            fBig = new Font(Theme.FontName, 15f, FontStyle.Bold);

            editor.Visible = false;
            editor.BorderStyle = BorderStyle.None;
            editor.BackColor = Theme.BgDeep;
            editor.ForeColor = Theme.GoldText;
            editor.Font = fBig;
            editor.TextAlign = HorizontalAlignment.Center;
            editor.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; EndEdit(true); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndEdit(false); }
            };
            editor.LostFocus += delegate { if (editor.Visible) EndEdit(true); };
            Controls.Add(editor);

            repeatTimer.Tick += delegate
            {
                repeatTimer.Interval = 70;
                if (pressHit != null && pressHit.Click != null) pressHit.Click();
                Invalidate();
            };
        }

        public void SetDeleteMode(bool on) { cardDeleteMode = on; }
        public void SetFamSelection(params int[] sel) { famSel = new List<int>(sel); }
        public void SetFamFocus(int id) { famFocus = id; }
        public void SetHover(string key) { hoverKey = key; }

        public void SetTab(int t) { tab = t; if (t == 0 && selDrink < 0 && Data.Drinks.Count > 1) { selDrink = Data.Drinks[1].Id; pendingAlc = 15; } }

        public void PlaceNear(Form btn)
        {
            var scr = Screen.FromControl(btn).WorkingArea;
            int gap = (int)(10 * s);
            int x = btn.Left - Width - gap;
            if (x < scr.Left) x = btn.Right + gap;
            int y = Math.Max(scr.Top + 4, Math.Min(btn.Top, scr.Bottom - Height - 4));
            Location = new Point(x, y);
        }

        // ------------------------------------------------------------ 交互
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var h = HitAt(e.Location);
            string k = h != null ? h.Key : null;
            if (k != hoverKey) { hoverKey = k; Cursor = h != null && h.Click != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverKey != null) { hoverKey = null; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var h = HitAt(e.Location);
            if (h == null || h.Click == null) return;
            pressKey = h.Key;
            pressHit = h;
            h.Click();
            if (h.Repeat) { repeatTimer.Interval = 400; repeatTimer.Start(); }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            repeatTimer.Stop();
            pressKey = null;
            pressHit = null;
            Invalidate();
        }

        Hit HitAt(Point p)
        {
            for (int i = hits.Count - 1; i >= 0; i--) if (hits[i].R.Contains(p)) return hits[i];
            return null;
        }

        void AddHit(RectangleF r, string key, Action click, bool repeat)
        {
            hits.Add(new Hit { R = r, Key = key, Click = click, Repeat = repeat });
        }

        // ------------------------------------------------------------ 数字输入
        void BeginEdit(RectangleF r, int initial, Action<int> commit)
        {
            editCommit = commit;
            int ex = GetWindowLong(Handle, -20);
            SetWindowLong(Handle, -20, ex & ~0x08000000);   // 暂时允许获得焦点，才能打字
            editor.Bounds = Rectangle.Round(r);
            editor.Text = initial.ToString();
            editor.Visible = true;
            Activate();
            SetForegroundWindow(Handle);
            editor.Focus();
            editor.SelectAll();
        }

        void EndEdit(bool apply)
        {
            if (!editor.Visible) return;
            editor.Visible = false;
            int v;
            if (apply && editCommit != null && int.TryParse(editor.Text.Trim(), out v)) editCommit(v);
            editCommit = null;
            int ex = GetWindowLong(Handle, -20);
            SetWindowLong(Handle, -20, ex | 0x08000000);
            var game = Data.GameWindow();
            if (game != IntPtr.Zero) SetForegroundWindow(game);   // 焦点还给游戏
            Invalidate();
        }

        // ------------------------------------------------------------ 绘制
        float X(float v) { return v * s; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            hits.Clear();
            var st = Data.State;

            // 外框：金色描边 + 内层暗红细线
            Draw.Stroke(g, new RectangleF(X(1.5f), X(1.5f), Width - X(3), Height - X(3)), X(13), Theme.Gold, X(2.2f));
            Draw.Stroke(g, new RectangleF(X(6), X(6), Width - X(12), Height - X(12)), X(9), Color.FromArgb(110, 122, 20, 48), X(1));

            // 标题栏
            if (Data.Icon != null)
            {
                var old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(Data.Icon, X(16), X(14), X(28), X(28));
                g.PixelOffsetMode = PixelOffsetMode.Default;
                g.InterpolationMode = old;
            }
            Draw.Text(g, "酒诡助手", fTitle, Theme.GoldText, new RectangleF(X(50), X(12), X(140), X(32)), StringAlignment.Near, StringAlignment.Center);
            string status = st.InMatch ? "对局中" : "不在对局中";
            Draw.Text(g, status, fSmall, st.InMatch ? Theme.Pink : Theme.Muted, new RectangleF(X(180), X(12), X(220), X(32)), StringAlignment.Far, StringAlignment.Center);
            IconButton(g, new RectangleF(W * s - X(44), X(15), X(26), X(26)), "x", "✕", delegate { Hide(); });

            // 页签
            string[] tabs = { "酒杯", "酒诡", "梵诡", "醉酒&硬币" };
            float[] tabW = { 58, 58, 58, 92 };
            float tabX = 16;
            for (int i = 0; i < 4; i++)
            {
                var r = new RectangleF(X(tabX), X(52), X(tabW[i]), X(30));
                tabX += tabW[i] + 6;
                bool on = tab == i;
                string key = "tab" + i;
                Draw.Fill(g, r, X(7), on ? Theme.Crimson : (hoverKey == key ? Theme.SlotHover : Theme.Slot));
                if (on) Draw.Stroke(g, r, X(7), Theme.Gold, X(1.2f));
                Draw.Text(g, tabs[i], fBold, on ? Theme.GoldText : Theme.Muted, r, StringAlignment.Center, StringAlignment.Center);
                int idx = i;
                AddHit(r, key, delegate { tab = idx; }, false);
            }

            // 自动翻杯开关（任何页都显示）
            var swLabel = new RectangleF(X(290), X(52), X(90), X(30));
            Draw.Text(g, "自动翻杯", fSmall, Theme.Muted, swLabel, StringAlignment.Far, StringAlignment.Center);
            var sw = new RectangleF(X(388), X(58), X(44), X(20));
            Draw.Fill(g, sw, X(10), st.AutoFlip ? Theme.Pink : Theme.Chip);
            Draw.Stroke(g, sw, X(10), st.AutoFlip ? Theme.Pink : Theme.Line, X(1));
            float knob = X(16);
            float kx = st.AutoFlip ? sw.Right - knob - X(2) : sw.X + X(2);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, sw.Y + X(2), knob, knob);
            AddHit(RectangleF.Union(swLabel, sw), "flip", delegate { Data.Send(Data.State.AutoFlip ? "bt_flip off" : "bt_flip on"); }, false);

            var content = new RectangleF(X(16), X(94), Width - X(32), Height - X(94) - X(44));
            if (tab == 0) PaintGlasses(g, content, st);
            else if (tab == 1) PaintCards(g, content, st);
            else if (tab == 2) PaintFam(g, new RectangleF(content.X, content.Y + X(36), content.Width, content.Height - X(36)), st);
            else PaintValues(g, content, st);

            // 底栏
            float fy = Height - X(36);
            using (var pen = new Pen(Color.FromArgb(80, Theme.Gold), X(1))) g.DrawLine(pen, X(18), fy - X(4), Width - X(18), fy - X(4));
            Draw.Text(g, "F8 隐藏 / 显示   ·   拖动图标可移动", fTiny, Theme.Muted, new RectangleF(X(18), fy, X(240), X(28)), StringAlignment.Near, StringAlignment.Center);
            LinkButton(g, new RectangleF(Width - X(196), fy + X(3), X(84), X(22)), "refresh", "刷新列表", delegate { Data.Send("bt_export"); });
            LinkButton(g, new RectangleF(Width - X(104), fy + X(3), X(86), X(22)), "quit", "关闭插件", delegate { owner.CloseProgram(); });
        }

        // ------------------------------------------------------------ 控件
        void IconButton(Graphics g, RectangleF r, string key, string glyph, Action click)
        {
            bool hv = hoverKey == key;
            Draw.Fill(g, r, X(6), hv ? Theme.Crimson : Theme.Slot);
            Draw.Text(g, glyph, fBold, hv ? Theme.GoldText : Theme.Muted, r, StringAlignment.Center, StringAlignment.Center);
            AddHit(r, key, click, false);
        }

        void LinkButton(Graphics g, RectangleF r, string key, string text, Action click)
        {
            bool hv = hoverKey == key;
            Draw.Fill(g, r, X(5), hv ? Theme.Slot : Theme.Bg);
            Draw.Text(g, text, fSmall, hv ? Theme.GoldText : Theme.Muted, r, StringAlignment.Center, StringAlignment.Center);
            AddHit(r, key, click, false);
        }

        void Chip(Graphics g, RectangleF r, string key, string text, bool on, Action click, bool repeat)
        {
            bool hv = hoverKey == key, pr = pressKey == key;
            Color bg = on ? Theme.Pink : (pr ? Theme.Crimson : hv ? Theme.SlotHover : Theme.Chip);
            Draw.Fill(g, r, r.Height / 2, bg);
            Draw.Stroke(g, r, r.Height / 2, on ? Theme.Pink : hv ? Theme.Gold : Theme.Line, X(1));
            Draw.Text(g, text, fSmall, on ? Color.FromArgb(42, 10, 26) : Theme.Text, r, StringAlignment.Center, StringAlignment.Center);
            AddHit(r, key, click, repeat);
        }

        void MainButton(Graphics g, RectangleF r, string key, string text, Action click)
        {
            bool hv = hoverKey == key, pr = pressKey == key;
            Draw.Fill(g, r, X(8), pr ? Theme.Pink : hv ? Theme.CrimsonHover : Theme.Crimson);
            Draw.Stroke(g, r, X(8), Theme.Gold, X(1.2f));
            Draw.Text(g, text, fBold, Theme.GoldText, r, StringAlignment.Center, StringAlignment.Center);
            AddHit(r, key, click, false);
        }

        // 数字框：点一下可以直接输入
        void NumberBox(Graphics g, RectangleF r, string key, int value, Action<int> commit)
        {
            bool hv = hoverKey == key;
            Draw.Fill(g, r, X(6), Theme.BgDeep);
            Draw.Stroke(g, r, X(6), hv ? Theme.Gold : Theme.Line, X(1));
            Draw.Text(g, value.ToString(), fBig, Theme.GoldText, r, StringAlignment.Center, StringAlignment.Center);
            var rr = r;
            AddHit(r, key, delegate { BeginEdit(RectangleF.Inflate(rr, -X(4), -X(6)), value, commit); }, false);
        }

        // − [数字] +
        float Stepper(Graphics g, float x, float y, string key, int value, Action<int> set)
        {
            float bh = X(30);
            Chip(g, new RectangleF(x, y, X(30), bh), key + "-", "−", false, delegate { set(value - 1); }, true);
            NumberBox(g, new RectangleF(x + X(36), y, X(64), bh), key + "n", value, set);
            Chip(g, new RectangleF(x + X(106), y, X(30), bh), key + "+", "+", false, delegate { set(value + 1); }, true);
            return x + X(142);
        }

        void NotInMatch(Graphics g, RectangleF r, string what)
        {
            Draw.Fill(g, r, X(10), Theme.BgDeep);
            Draw.Stroke(g, r, X(10), Theme.Line, X(1));
            Draw.Text(g, what, fBody, Theme.Muted, r, StringAlignment.Center, StringAlignment.Center);
        }

        // ------------------------------------------------------------ 页：酒杯
        void PaintGlasses(Graphics g, RectangleF c, GameState st)
        {
            if (!st.InMatch) { NotInMatch(g, new RectangleF(c.X, c.Y, c.Width, X(160)), "进入对局后这里会显示三杯酒"); return; }
            string[] names = { "", "左", "中", "右" };
            float gap = X(10);
            float sw = (c.Width - gap * 2) / 3, sh = X(168);

            // 准备阶段：杯子还没倒，显示这回合备好的酒
            if (st.Glasses.Count == 0)
            {
                int n = Math.Max(1, Math.Min(st.Prep.Count, 6));
                if (st.Prep.Count == 0)
                {
                    NotInMatch(g, new RectangleF(c.X, c.Y, c.Width, sh), "等这回合的酒备好后显示");
                }
                else
                {
                    float pw = (c.Width - gap * (n - 1)) / n;
                    for (int i = 0; i < n; i++)
                    {
                        var pi = st.Prep[i];
                        var r = new RectangleF(c.X + i * (pw + gap), c.Y, pw, sh);
                        Draw.Fill(g, r, X(10), Theme.Slot);
                        Draw.Stroke(g, r, X(10), Theme.Line, X(1));
                        Draw.Text(g, "备酒 " + (i + 1), fBold, Theme.Muted, new RectangleF(r.X, r.Y + X(4), r.Width, X(20)), StringAlignment.Center, StringAlignment.Center);
                        Draw.ImageFit(g, Data.DrinkImage(pi.DrinkId), new RectangleF(r.X + X(8), r.Y + X(26), r.Width - X(16), X(84)), false);
                        Draw.Text(g, pi.Name, fBold, Theme.Text, new RectangleF(r.X + X(4), r.Y + X(112), r.Width - X(8), X(20)), StringAlignment.Center, StringAlignment.Center);
                        Draw.Text(g, pi.Alcohol + " 度", fBody, Theme.GoldText, new RectangleF(r.X, r.Y + X(132), r.Width, X(18)), StringAlignment.Center, StringAlignment.Center);
                    }
                }
                PaintSelectControls(g, new RectangleF(c.X, c.Y + sh + X(12), c.Width, X(76)), st);
                return;
            }

            for (int i = 1; i <= 3; i++)
            {
                var r = new RectangleF(c.X + (i - 1) * (sw + gap), c.Y, sw, sh);
                string key = "glass" + i;
                bool isSel = selGlass == i;
                Draw.Fill(g, r, X(10), hoverKey == key ? Theme.SlotHover : Theme.Slot);
                Draw.Stroke(g, r, X(10), isSel ? Theme.Pink : Theme.Line, isSel ? X(2) : X(1));
                Draw.Text(g, names[i], fBold, isSel ? Theme.Pink : Theme.Muted, new RectangleF(r.X, r.Y + X(4), r.Width, X(20)), StringAlignment.Center, StringAlignment.Center);
                GlassInfo gi;
                if (st.Glasses.TryGetValue(i, out gi))
                {
                    Draw.ImageFit(g, Data.DrinkImage(gi.DrinkId), new RectangleF(r.X + X(8), r.Y + X(26), r.Width - X(16), X(84)), false);
                    Draw.Text(g, gi.Name, fBold, Theme.Text, new RectangleF(r.X + X(4), r.Y + X(112), r.Width - X(8), X(20)), StringAlignment.Center, StringAlignment.Center);
                    Draw.Text(g, gi.Alcohol + " 度", fBody, Theme.GoldText, new RectangleF(r.X, r.Y + X(132), r.Width, X(18)), StringAlignment.Center, StringAlignment.Center);
                    if (!gi.Opened) Draw.Text(g, "未翻开", fTiny, Theme.Muted, new RectangleF(r.X, r.Y + X(149), r.Width, X(16)), StringAlignment.Center, StringAlignment.Center);
                    if (gi.Sel == "p" || gi.Sel == "e")
                    {
                        bool pl = gi.Sel == "p";
                        string tagText = pl ? "玩家选了" : "梵·醺儿选了";
                        var tag = new RectangleF(r.X + X(6), r.Y + X(26), r.Width - X(12), X(18));
                        Draw.Fill(g, tag, X(9), pl ? Theme.YouBar : Theme.FamBar);
                        Draw.Text(g, tagText, fTiny, Color.White, tag, StringAlignment.Center, StringAlignment.Center);
                    }
                }
                else Draw.Text(g, "（没有酒杯）", fSmall, Theme.Muted, r, StringAlignment.Center, StringAlignment.Center);
                int idx = i;
                AddHit(r, key, delegate { selGlass = idx; }, false);
            }

            // 选杯控制
            var ctl = new RectangleF(c.X, c.Y + sh + X(10), c.Width, X(76));
            PaintSelectControls(g, ctl, st);

            // 换杯区
            var ed = new RectangleF(c.X, ctl.Bottom + X(10), c.Width, c.Bottom - (ctl.Bottom + X(10)));
            Draw.Fill(g, ed, X(10), Theme.BgDeep);
            Draw.Stroke(g, ed, X(10), Theme.Line, X(1));
            var sel = Data.FindDrink(selDrink);
            Draw.Text(g, "把" + names[selGlass] + "杯换成：", fSmall, Theme.Muted, new RectangleF(ed.X + X(12), ed.Y + X(6), X(80), X(20)), StringAlignment.Near, StringAlignment.Center);
            if (sel != null)
                Draw.Text(g, sel.Name, fBold, Theme.GoldText, new RectangleF(ed.X + X(88), ed.Y + X(6), ed.Width - X(100), X(20)), StringAlignment.Near, StringAlignment.Center);

            if (Data.Drinks.Count == 0)
            {
                Draw.Text(g, "酒列表加载中…", fBody, Theme.Muted, ed, StringAlignment.Center, StringAlignment.Center);
                return;
            }
            // 酒格只放图和度数；鼠标移上去在格子上方浮出酒名
            int cols = 6;
            float cw = (ed.Width - X(16)) / cols, ch = X(72);
            DrinkInfo hoverDrink = null;
            RectangleF hoverRect = RectangleF.Empty;
            for (int i = 0; i < Data.Drinks.Count; i++)
            {
                var d = Data.Drinks[i];
                var r = new RectangleF(ed.X + X(8) + (i % cols) * cw, ed.Y + X(28) + (i / cols) * ch, cw - X(4), ch - X(4));
                string key = "drink" + d.Id;
                bool on = selDrink == d.Id, hv = hoverKey == key;
                if (hv) { hoverDrink = d; hoverRect = r; }
                if (on || hv) Draw.Fill(g, r, X(8), on ? Color.FromArgb(90, Theme.Pink) : Theme.Slot);
                if (on) Draw.Stroke(g, r, X(8), Theme.Pink, X(1.5f));
                else if (hv) Draw.Stroke(g, r, X(8), Theme.Gold, X(1));
                Draw.ImageFit(g, Data.DrinkImage(d.Id), new RectangleF(r.X + X(4), r.Y + X(3), r.Width - X(8), X(48)), false);
                Draw.Text(g, d.Alcohol + " 度", fTiny, Theme.GoldText, new RectangleF(r.X, r.Y + X(51), r.Width, X(14)), StringAlignment.Center, StringAlignment.Center);
                var dd = d;
                AddHit(r, key, delegate { selDrink = dd.Id; pendingAlc = dd.Alcohol; }, false);
            }
            if (hoverDrink != null)
            {
                SizeF sz = g.MeasureString(hoverDrink.Name, fSmall);
                float tw = sz.Width + X(16), th = X(24);
                float tx = Math.Max(ed.X + X(4), Math.Min(ed.Right - tw - X(4), hoverRect.X + hoverRect.Width / 2 - tw / 2));
                var tip = new RectangleF(tx, hoverRect.Y - th + X(2), tw, th);
                Draw.Fill(g, tip, X(6), Color.FromArgb(240, 20, 11, 24));
                Draw.Stroke(g, tip, X(6), Theme.Gold, X(1));
                Draw.Text(g, hoverDrink.Name, fSmall, Theme.GoldText, tip, StringAlignment.Center, StringAlignment.Center);
            }

            float rowY = ed.Y + X(28) + ((Data.Drinks.Count + cols - 1) / cols) * ch + X(4);
            if (sel == null)
            {
                Draw.Text(g, "先点一种酒", fSmall, Theme.Muted, new RectangleF(ed.X + X(12), rowY, ed.Width, X(30)), StringAlignment.Near, StringAlignment.Center);
                return;
            }
            Draw.Text(g, "度数", fSmall, Theme.Muted, new RectangleF(ed.X + X(12), rowY, X(34), X(30)), StringAlignment.Near, StringAlignment.Center);
            float x = Stepper(g, ed.X + X(46), rowY, "alc", pendingAlc, delegate(int v) { pendingAlc = v; });
            int[] quick = { sel.Alcohol, 0, 9, 99 };
            string[] quickLabel = { "原始", "0", "9", "99" };
            for (int i = 0; i < quick.Length; i++)
            {
                int v = quick[i];
                Chip(g, new RectangleF(x + i * X(38), rowY + X(3), X(35), X(24)), "q" + i, quickLabel[i], pendingAlc == v && i > 0, delegate { pendingAlc = v; }, false);
            }
            int pos = selGlass, id = selDrink;
            MainButton(g, new RectangleF(ed.Right - X(76), rowY, X(66), X(30)), "apply", "换杯", delegate
            {
                Data.Send("bt_glass " + pos + " " + id + " " + pendingAlc);
            });
        }

        // 梵·醺儿喝哪杯 / 多喝一杯（各生效一次）
        void PaintSelectControls(Graphics g, RectangleF r, GameState st)
        {
            Draw.Fill(g, r, X(10), Theme.Slot);
            Draw.Stroke(g, r, X(10), Theme.Line, X(1));
            float lx = r.X + X(12), cx = r.X + X(118);
            float y1 = r.Y + X(8), y2 = r.Y + X(42);

            Draw.Text(g, "梵·醺儿喝哪杯", fSmall, Theme.Muted, new RectangleF(lx, y1, X(104), X(26)), StringAlignment.Near, StringAlignment.Center);
            // 顺序：左 中 右 随机（FamPick：1=左 2=中 3=右 0=随机）
            string[] pick = { "左", "中", "右", "随机" };
            int[] pickVal = { 1, 2, 3, 0 };
            for (int i = 0; i < 4; i++)
            {
                int v = pickVal[i];
                Chip(g, new RectangleF(cx + i * X(54), y1 + X(1), X(48), X(24)), "fp" + v, pick[i], st.FamPick == v, delegate
                {
                    Data.State.FamPick = v;
                    Data.Send("bt_fampick " + v);
                }, false);
            }

            Draw.Text(g, "梵·醺儿喝两杯", fSmall, Theme.Muted, new RectangleF(lx, y2, X(104), X(26)), StringAlignment.Near, StringAlignment.Center);
            string[] keys = { "enemy", "none" };
            string[] labels = { "开启", "关闭" };
            for (int i = 0; i < 2; i++)
            {
                string k = keys[i];
                Chip(g, new RectangleF(cx + i * X(54), y2 + X(1), X(48), X(24)), "db" + k, labels[i], st.Double == k, delegate
                {
                    Data.State.Double = k;
                    Data.Send("bt_double " + k);
                }, false);
            }
            bool pending = st.FamPick > 0 || st.Double != "none";
            Draw.Text(g, pending ? "待生效" : "", fTiny, Theme.Pink, new RectangleF(r.Right - X(70), y2, X(60), X(26)), StringAlignment.Far, StringAlignment.Center);
        }

        static string ShortName(string n)
        {
            // 名字太长时去掉前缀，比如“地狱龙舌兰”→“龙舌兰”
            if (n.Length > 5 && n.StartsWith("地狱")) return n.Substring(2);
            if (n.Length > 5) return n.Substring(n.Length - 4);
            return n;
        }

        // ------------------------------------------------------------ 页：酒诡卡
        void PaintCards(Graphics g, RectangleF c, GameState st)
        {
            // 两行布局，左边是选项，右边一列是开关（同宽、靠右对齐）
            //   第一行：使用等级 原样 1 2 3 MAX ……………… 无视醉酒度
            //   第二行：加卡 删卡（手牌 n） ……………………… 效果说明（删卡模式下是"全部删除"）
            float y1 = c.Y + X(1), y2 = c.Y + X(35), rowH = X(26), rightW = X(104);

            Draw.Text(g, "使用等级", fSmall, Theme.Muted, new RectangleF(c.X + X(2), y1, X(62), rowH), StringAlignment.Near, StringAlignment.Center);
            var rankVals = new List<int> { 0 };
            var rankLabels = new List<string> { "原样" };
            for (int r = 1; r < Data.TrickMaxRank; r++) { rankVals.Add(r); rankLabels.Add(r.ToString()); }
            rankVals.Add(99); rankLabels.Add("MAX");
            float rx = c.X + X(66);
            int curRank = st.TrickRank >= Data.TrickMaxRank ? 99 : st.TrickRank;
            for (int i = 0; i < rankVals.Count; i++)
            {
                int v = rankVals[i];
                Chip(g, new RectangleF(rx, y1, X(42), rowH), "trickRank" + v, rankLabels[i], curRank == v, delegate
                {
                    Data.Send("bt_trickrank " + v);
                }, false);
                rx += X(47);
            }

            Chip(g, new RectangleF(c.X, y2, X(64), rowH), "modeAdd", "加卡", !cardDeleteMode, delegate { cardDeleteMode = false; }, false);
            Chip(g, new RectangleF(c.X + X(70), y2, X(118), rowH), "modeDel", "删卡（手牌 " + st.Hand.Count + "）", cardDeleteMode, delegate { cardDeleteMode = true; }, false);
            Chip(g, new RectangleF(c.Right - rightW, y1, rightW, rowH), "trickFree", "无视醉酒度", st.TrickFree, delegate
            {
                Data.Send("bt_trickfree " + (Data.State.TrickFree ? "off" : "on"));
            }, false);

            float top = c.Y + X(70);
            if (cardDeleteMode) { PaintHand(g, new RectangleF(c.X, top, c.Width, c.Bottom - top), st); return; }

            // 第二行右边：效果说明开关
            Chip(g, new RectangleF(c.Right - rightW, y2, rightW, rowH), "trickDesc", Data.ShowTrickDesc ? "效果说明：开" : "效果说明：关", Data.ShowTrickDesc, delegate
            {
                Data.ShowTrickDesc = !Data.ShowTrickDesc;
                Data.SaveOverlaySettings();
            }, false);
            string note = st.InMatch ? (st.Added > 0 ? "点卡面加入手牌 · 本局已加 " + st.Added + " 张" : "点卡面加入手牌") : "对局中才能加卡";
            Draw.Text(g, note, fTiny, st.InMatch ? Theme.Muted : Theme.Pink, new RectangleF(c.X, top - X(4), c.Width, X(20)), StringAlignment.Near, StringAlignment.Center);
            top += X(18);
            TrickInfo hoverTrick = null;
            RectangleF hoverCell = RectangleF.Empty;

            if (Data.Tricks.Count == 0) { NotInMatch(g, new RectangleF(c.X, top, c.Width, X(120)), "卡列表加载中…"); return; }
            int cols = 6;
            float cw = c.Width / cols, ch = X(132);
            for (int i = 0; i < Data.Tricks.Count; i++)
            {
                var t = Data.Tricks[i];
                var cell = new RectangleF(c.X + (i % cols) * cw, top + (i / cols) * ch, cw, ch);
                string key = "card" + t.Id;
                bool hv = hoverKey == key, pr = pressKey == key;
                var art = new RectangleF(cell.X + X(5), cell.Y + X(2), cw - X(10), (cw - X(10)) * 1.72f);
                if (hv || pr) Draw.Fill(g, RectangleF.Inflate(art, X(3), X(3)), X(6), pr ? Theme.Pink : Theme.Gold);
                var img = Data.CardImage(t.Id);
                if (img != null) Draw.ImageFit(g, img, art, false);
                else { Draw.Fill(g, art, X(5), Theme.Crimson); Draw.Stroke(g, art, X(5), Theme.Gold, X(1)); }
                string lv = null, name = t.Name;
                int p = name.IndexOf(" Lv.");
                if (p > 0) { lv = name.Substring(p + 1); name = name.Substring(0, p); }
                if (lv != null)
                {
                    var tag = new RectangleF(art.Right - X(40), art.Bottom - X(19), X(38), X(17));
                    Draw.Fill(g, tag, X(4), Color.FromArgb(225, 20, 11, 24));
                    string lvText = lv.Replace("Lv. ", "Lv");
                    if (lvText == "LvMAX") lvText = "MAX";
                    Draw.Text(g, lvText, fTiny, Theme.GoldText, tag, StringAlignment.Center, StringAlignment.Center);
                }
                Draw.Text(g, name, fTiny, hv ? Theme.GoldText : Theme.Text, new RectangleF(cell.X, art.Bottom + X(2), cw, X(16)), StringAlignment.Center, StringAlignment.Center);
                var tt = t;
                if (hv) { hoverTrick = t; hoverCell = cell; }
                AddHit(cell, key, delegate
                {
                    if (!Data.State.InMatch) { Toast.Show("对局中才能加卡"); return; }
                    Data.Send("bt_addtrick " + tt.Id + " 1");
                }, false);
            }
            if (Data.ShowTrickDesc && hoverTrick != null && hoverTrick.Descs.Count > 0)
                PaintTrickDesc(g, c, hoverCell, hoverTrick, st);
        }

        // 鼠标所指卡牌的效果说明：每个等级一行，当前选定的使用等级高亮
        void PaintTrickDesc(Graphics g, RectangleF c, RectangleF cell, TrickInfo t, GameState st)
        {
            float pad = X(10), w = c.Width;
            // 按顺序编号：第 1 条是 Lv1，最后一条是 MAX（不管游戏内部从 0 还是 1 编号）
            int maxR = t.Descs.Count;
            int hi = st.TrickRank <= 0 ? -1 : Math.Min(st.TrickRank, maxR);
            var rows = new List<KeyValuePair<string, string>>();
            int ord = 0;
            foreach (var kv in t.Descs)
            {
                ord++;
                string label = maxR == 1 ? "" : (ord == maxR ? "MAX" : "Lv" + ord);
                rows.Add(new KeyValuePair<string, string>(label, kv.Value));
            }
            float labelW = t.Descs.Count == 1 ? 0 : X(40);
            float textW = w - pad * 2 - labelW;
            var heights = new List<float>();
            float h = pad + X(24);
            foreach (var row in rows)
            {
                float rh = (float)Math.Ceiling(g.MeasureString(row.Value, fSmall, (int)textW).Height) + X(4);
                heights.Add(rh); h += rh;
            }
            h += pad - X(4);
            // 放在所指卡的下方；放不下就放上方
            float y = cell.Bottom + X(4);
            if (y + h > c.Bottom) y = cell.Y - h - X(4);
            if (y < c.Y) y = c.Y;
            var box = new RectangleF(c.X, y, w, h);
            Draw.Fill(g, box, X(8), Color.FromArgb(245, 20, 11, 24));
            Draw.Stroke(g, box, X(8), Theme.Gold, X(1.2f));
            string nm = t.Name;
            int p = nm.IndexOf(" Lv.");
            if (p > 0) nm = nm.Substring(0, p);
            Draw.Text(g, nm, fBold, Theme.GoldText, new RectangleF(box.X + pad, box.Y + pad - X(2), w - pad * 2, X(22)), StringAlignment.Near, StringAlignment.Center);
            float ry = box.Y + pad + X(24);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                bool on = i + 1 == hi;
                if (on) Draw.Fill(g, new RectangleF(box.X + X(4), ry - X(1), w - X(8), heights[i]), X(4), Color.FromArgb(70, Theme.Pink));
                if (labelW > 0)
                    Draw.Text(g, row.Key, fTiny, on ? Theme.Pink : Theme.GoldText, new RectangleF(box.X + pad, ry, labelW, X(20)), StringAlignment.Near, StringAlignment.Center);
                using (var b = new SolidBrush(Theme.Text))
                    g.DrawString(row.Value, fSmall, b, new RectangleF(box.X + pad + labelW, ry, textW, heights[i]));
                ry += heights[i];
            }
        }

        // 梵诡页：勾选要生效的梵诡（最多 2 个），点「发动」后当前回合起生效
        void PaintFam(Graphics g, RectangleF c, GameState st)
        {
            // 右上：发动按钮
            MainButton(g, new RectangleF(c.Right - X(120), c.Y - X(36), X(120), X(28)), "famGo",
                famSel.Count > 0 ? "发动选中（" + famSel.Count + "）" : "发动选中", delegate
                {
                    if (!Data.State.InMatch) { Toast.Show("对局中才能发动梵诡"); return; }
                    if (famSel.Count == 0) { Toast.Show("先点选要生效的梵诡"); return; }
                    var ids = new List<string>();
                    foreach (int id in famSel) ids.Add(id.ToString());
                    Data.Send("bt_famset " + string.Join(" ", ids.ToArray()));
                });

            // 说明行：计量槽 + 当前生效
            string active = "";
            foreach (var f in st.FamActive) active += (active.Length > 0 ? "、" : "") + f.Name;
            string note = !st.InMatch ? "对局中才能发动梵诡" :
                (st.FamGauge >= 0 ? "计量槽 " + st.FamGauge + "/" + st.FamGaugeMax + " · " : "") +
                (active.Length > 0 ? "当前生效：" + active : "当前没有生效的梵诡");
            Draw.Text(g, note, fTiny, st.InMatch ? Theme.Muted : Theme.Pink, new RectangleF(c.X, c.Y - X(4), c.Width - X(110), X(20)), StringAlignment.Near, StringAlignment.Center);
            if (famSel.Count > 0)
                Chip(g, new RectangleF(c.Right - X(84), c.Y - X(3), X(84), X(18)), "famClear", "取消勾选", false, delegate { famSel.Clear(); }, false);
            // 发动按钮左边：清除当前生效的梵诡
            Chip(g, new RectangleF(c.Right - X(232), c.Y - X(35), X(104), X(26)), "famRemove", "清除当前梵诡", false, delegate
            {
                if (!Data.State.InMatch) { Toast.Show("对局中才能清除梵诡"); return; }
                if (Data.State.FamActive.Count == 0) { Toast.Show("现在没有生效的梵诡"); return; }
                Data.Send("bt_famclear");
            }, false);
            // 左上空位：提示最多两个
            Draw.Text(g, "最多同时生效 2 个", fTiny, Theme.Muted,
                new RectangleF(c.X, c.Y - X(36), c.Width - X(236), X(28)), StringAlignment.Near, StringAlignment.Center);

            float top = c.Y + X(20);
            if (Data.Fams.Count == 0)
            {
                NotInMatch(g, new RectangleF(c.X, top, c.Width, X(120)), st.InMatch ? "梵诡列表加载中…点下方「刷新列表」" : "进入对局后显示梵诡列表");
                return;
            }

            // 上：三列名称格（勾选框 + 名称，生效中的右边有绿点）；下：说明框
            int cols = 3, n = Data.Fams.Count, rows = (n + cols - 1) / cols;
            float gap = X(5);
            float cw = (c.Width - gap * (cols - 1)) / cols;
            float detailMin = X(110);
            float rh = Math.Max(X(26), Math.Min(X(34), (c.Bottom - top - detailMin - X(8)) / rows));
            FamInfo shown = null;
            for (int i = 0; i < n; i++)
            {
                var f = Data.Fams[i];
                var r = new RectangleF(c.X + (i % cols) * (cw + gap), top + (i / cols) * rh, cw, rh - X(4));
                string key = "fam" + f.Id;
                bool hv = hoverKey == key, pr = pressKey == key;
                bool on = famSel.Contains(f.Id);
                bool isActive = false;
                foreach (var a in st.FamActive) if (a.Id == f.Id) isActive = true;
                if (hv) shown = f;

                Draw.Fill(g, r, X(7), pr ? Theme.Crimson : on ? Color.FromArgb(90, 228, 58, 156) : hv ? Theme.SlotHover : Theme.Slot);
                Draw.Stroke(g, r, X(7), on ? Theme.Pink : hv ? Theme.Gold : Theme.Line, on ? X(1.6f) : X(1));

                var box = new RectangleF(r.X + X(7), r.Y + (r.Height - X(13)) / 2, X(13), X(13));
                Draw.Fill(g, box, X(3), on ? Theme.Pink : Theme.BgDeep);
                Draw.Stroke(g, box, X(3), on ? Theme.Pink : Theme.Line, X(1));
                if (on) Draw.Text(g, "✓", fTiny, Color.FromArgb(42, 10, 26), box, StringAlignment.Center, StringAlignment.Center);

                Draw.Text(g, f.Name, fSmall, on ? Theme.GoldText : Theme.Text,
                    new RectangleF(box.Right + X(5), r.Y, r.Width - X(36), r.Height), StringAlignment.Near, StringAlignment.Center);
                if (isActive)
                    using (var b = new SolidBrush(Theme.YouBar))
                        g.FillEllipse(b, r.Right - X(13), r.Y + (r.Height - X(7)) / 2, X(7), X(7));

                int fid = f.Id;
                AddHit(r, key, delegate
                {
                    famFocus = fid;
                    if (famSel.Contains(fid)) famSel.Remove(fid);
                    else { famSel.Add(fid); while (famSel.Count > 2) famSel.RemoveAt(0); }   // 最多两个，多了换掉最早选的
                }, false);
            }

            // 说明框：鼠标所在的梵诡，没有就显示最后点过的
            if (shown == null) foreach (var f in Data.Fams) if (f.Id == famFocus) shown = f;
            float dy = top + rows * rh + X(4);
            var detail = new RectangleF(c.X, dy, c.Width, c.Bottom - dy);
            Draw.Fill(g, detail, X(10), Theme.BgDeep);
            Draw.Stroke(g, detail, X(10), Theme.Line, X(1));
            if (shown == null)
            {
                Draw.Text(g, "鼠标移到梵诡上查看说明 · 绿点 = 正在生效", fSmall, Theme.Muted, detail, StringAlignment.Center, StringAlignment.Center);
                return;
            }
            bool shownActive = false;
            foreach (var a in st.FamActive) if (a.Id == shown.Id) shownActive = true;
            Draw.Text(g, shown.Name + (shownActive ? "（生效中）" : ""), fBold, shownActive ? Theme.YouBarLight : Theme.GoldText,
                new RectangleF(detail.X + X(14), detail.Y + X(10), detail.Width - X(28), X(22)), StringAlignment.Near, StringAlignment.Center);
            Draw.Text(g, shown.Desc.Length > 0 ? shown.Desc : "（游戏里没有读到说明文字）", fBody, Theme.Text,
                new RectangleF(detail.X + X(14), detail.Y + X(38), detail.Width - X(28), detail.Height - X(46)), StringAlignment.Near, StringAlignment.Near);
        }

        // 删卡模式：显示玩家手上的卡，点一张删一张
        void PaintHand(Graphics g, RectangleF c, GameState st)
        {
            Draw.Text(g, "点卡面删除手牌", fTiny, Theme.Muted, new RectangleF(c.X, c.Y - X(4), X(300), X(20)), StringAlignment.Near, StringAlignment.Center);
            if (st.Hand.Count > 0)
                Chip(g, new RectangleF(c.Right - X(104), c.Y - X(35), X(104), X(26)), "delAll", "全部删除", false, delegate
                {
                    var r = MessageBox.Show("确定删除手上全部 " + Data.State.Hand.Count + " 张酒诡卡吗？\n删掉后不会还回来。", "酒诡助手",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2, MessageBoxOptions.DefaultDesktopOnly);
                    if (r == DialogResult.Yes) Data.Send("bt_removetrick all");
                }, false);
            float top = c.Y + X(18);
            if (st.Hand.Count == 0) { NotInMatch(g, new RectangleF(c.X, top, c.Width, X(120)), "手上没有酒诡卡"); return; }

            int cols = 6;
            float cw = c.Width / cols, ch = X(132);
            int max = Math.Min(st.Hand.Count, cols * 3);
            for (int i = 0; i < max; i++)
            {
                var h = st.Hand[i];
                var cell = new RectangleF(c.X + (i % cols) * cw, top + (i / cols) * ch, cw, ch);
                string key = "hand" + i;
                bool hv = hoverKey == key, pr = pressKey == key;
                var art = new RectangleF(cell.X + X(5), cell.Y + X(2), cw - X(10), (cw - X(10)) * 1.72f);
                if (hv || pr) Draw.Fill(g, RectangleF.Inflate(art, X(3), X(3)), X(6), Theme.Pink);
                var img = Data.CardImage(h.Id);
                if (img != null) Draw.ImageFit(g, img, art, false);
                else { Draw.Fill(g, art, X(5), Theme.Crimson); Draw.Stroke(g, art, X(5), Theme.Gold, X(1)); }
                string lv = null, name = h.Name;
                int p = name.IndexOf(" Lv.");
                if (p > 0) { lv = name.Substring(p + 1); name = name.Substring(0, p); }
                if (lv != null)
                {
                    var tag = new RectangleF(art.Right - X(40), art.Bottom - X(19), X(38), X(17));
                    Draw.Fill(g, tag, X(4), Color.FromArgb(225, 20, 11, 24));
                    string lvText = lv.Replace("Lv. ", "Lv");
                    if (lvText == "LvMAX") lvText = "MAX";
                    Draw.Text(g, lvText, fTiny, Theme.GoldText, tag, StringAlignment.Center, StringAlignment.Center);
                }
                if (hv)
                {
                    Draw.Fill(g, art, X(5), Color.FromArgb(150, 20, 0, 10));
                    Draw.Text(g, "✕\n删除", fBold, Color.White, art, StringAlignment.Center, StringAlignment.Center);
                }
                Draw.Text(g, name, fTiny, hv ? Theme.Pink : Theme.Text, new RectangleF(cell.X, art.Bottom + X(2), cw, X(16)), StringAlignment.Center, StringAlignment.Center);
                var hh = h;
                AddHit(cell, key, delegate { Data.Send("bt_removetrick " + hh.Index + " " + hh.Id); }, false);
            }
            if (st.Hand.Count > max)
                Draw.Text(g, "还有 " + (st.Hand.Count - max) + " 张没显示，可用「全部删除」", fTiny, Theme.Muted,
                    new RectangleF(c.X, top + 3 * ch, c.Width, X(18)), StringAlignment.Near, StringAlignment.Center);
        }

        // ------------------------------------------------------------ 页：数值
        void PaintValues(Graphics g, RectangleF c, GameState st)
        {
            float y = c.Y;
            // 梵·醺儿在前、玩家在后；进度条颜色取自游戏计分板（左粉 = 梵·醺儿，右青绿 = 玩家）
            y = DrinkerBlock(g, c.X, y, c.Width, "梵·醺儿", "enemy", st.HasEnemy && st.InMatch, st.EnemyAlc, st.EnemyMax, Theme.FamBar, Theme.FamBarLight, "醉酒度上限");
            y += X(10);
            y = DrinkerBlock(g, c.X, y, c.Width, "玩家", "player", st.HasPlayer && st.InMatch, st.PlayerAlc, st.PlayerMax, Theme.YouBar, Theme.YouBarLight, "醉酒度上限");
            y += X(10);

            // 硬币
            var box = new RectangleF(c.X, y, c.Width, X(112));
            Draw.Fill(g, box, X(10), Theme.Slot);
            Draw.Stroke(g, box, X(10), Theme.Line, X(1));
            Draw.Text(g, "硬币", fBold, Theme.Text, new RectangleF(box.X + X(12), box.Y + X(8), X(120), X(22)), StringAlignment.Near, StringAlignment.Center);
            Draw.Text(g, st.Coin >= 0 ? st.Coin.ToString() : "—", fBig, Theme.GoldText, new RectangleF(box.Right - X(160), box.Y + X(4), X(148), X(28)), StringAlignment.Far, StringAlignment.Center);
            // 硬币上限 999
            string[] addLabels = { "−100", "−10", "+10", "+100", "清零", "加满" };
            string[] addCmds = { "bt_coin -100", "bt_coin -10", "bt_coin 10", "bt_coin 100", "bt_setcoin 0", "bt_setcoin 999" };
            for (int i = 0; i < addLabels.Length; i++)
            {
                string cmd = addCmds[i];
                Chip(g, new RectangleF(box.X + X(12) + i * X(66), box.Y + X(40), X(60), X(26)), "coin" + i, addLabels[i], false, delegate
                {
                    Data.Send(cmd);
                }, false);
            }
            // 数字框和上面醉酒度的四个数字框对齐（同样在 x=132、宽 64）
            float ry = box.Y + X(74);
            Draw.Text(g, "自定义", fSmall, Theme.Muted, new RectangleF(box.X + X(12), ry, X(54), X(30)), StringAlignment.Near, StringAlignment.Center);
            MainButton(g, new RectangleF(box.X + X(68), ry, X(58), X(30)), "coinSet", "设为", delegate { Data.Send("bt_setcoin " + customCoin); });
            NumberBox(g, new RectangleF(box.X + X(132), ry, X(64), X(30)), "coinCustom", customCoin, delegate(int v) { customCoin = Math.Max(0, Math.Min(999, Math.Abs(v))); });
            MainButton(g, new RectangleF(box.X + X(202), ry, X(60), X(30)), "coinSub", "减少", delegate { Data.Send("bt_coin -" + customCoin); });
            MainButton(g, new RectangleF(box.X + X(268), ry, X(60), X(30)), "coinAdd", "增加", delegate { Data.Send("bt_coin " + customCoin); });
        }

        float DrinkerBlock(Graphics g, float x, float y, float w, string title, string who, bool active, int cur, int max, Color barColor, Color barLight, string maxLabel)
        {
            var box = new RectangleF(x, y, w, X(140));
            Draw.Fill(g, box, X(10), Theme.Slot);
            Draw.Stroke(g, box, X(10), Theme.Line, X(1));
            Draw.Text(g, title + " 醉酒度", fBold, Theme.Text, new RectangleF(box.X + X(12), box.Y + X(8), X(130), X(22)), StringAlignment.Near, StringAlignment.Center);
            if (!active)
            {
                Draw.Text(g, "对局中才能修改", fSmall, Theme.Muted, new RectangleF(box.X, box.Y + X(30), box.Width, box.Height - X(30)), StringAlignment.Center, StringAlignment.Center);
                return box.Bottom;
            }
            Draw.Text(g, cur + " / " + max, fBig, Theme.GoldText, new RectangleF(box.Right - X(160), box.Y + X(4), X(148), X(28)), StringAlignment.Far, StringAlignment.Center);
            var bar = new RectangleF(box.X + X(12), box.Y + X(36), box.Width - X(24), X(10));
            Draw.Fill(g, bar, X(5), Theme.BgDeep);
            float pct = max > 0 ? Math.Max(0f, Math.Min(1f, cur / (float)max)) : 0f;
            if (pct > 0)
            {
                var fill = new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * pct), bar.Height);
                using (var path = Draw.Round(fill, X(5)))
                using (var br = new LinearGradientBrush(new RectangleF(fill.X - 1, fill.Y, fill.Width + 2, fill.Height), barColor, barLight, LinearGradientMode.Horizontal))
                    g.FillPath(br, path);
            }

            // 醉酒度
            float ry = box.Y + X(56);
            Draw.Text(g, "醉酒度", fSmall, Theme.Muted, new RectangleF(box.X + X(12), ry, X(80), X(30)), StringAlignment.Near, StringAlignment.Center);
            float nx = Stepper(g, box.X + X(96), ry, who + "alc", cur, delegate(int v)
            {
                v = Math.Max(0, v);
                SetLocal(who, true, v);
                Data.Send("bt_alc " + who + " " + v);
            });
            // 快捷：清零 / 一半（向上取整）/ 上限 / 上限+10
            string[] qLabel = { "清零", "一半", "上限", "上限+10" };
            int[] qVal = { 0, (max + 1) / 2, max, max + 10 };
            float qx = nx + X(4);
            for (int i = 0; i < 4; i++)
            {
                int v = Math.Max(0, qVal[i]);
                float qw = i == 3 ? X(52) : X(38);
                Chip(g, new RectangleF(qx, ry + X(3), qw, X(24)), who + "q" + i, qLabel[i], false, delegate
                {
                    SetLocal(who, true, v);
                    Data.Send("bt_alc " + who + " " + v);
                }, false);
                qx += qw + X(4);
            }

            // 上限
            float my = box.Y + X(98);
            Draw.Text(g, maxLabel, fSmall, Theme.Muted, new RectangleF(box.X + X(12), my, X(84), X(30)), StringAlignment.Near, StringAlignment.Center);
            Stepper(g, box.X + X(96), my, who + "max", max, delegate(int v)
            {
                v = Math.Max(1, v);
                SetLocal(who, false, v);
                Data.Send("bt_max " + who + " " + v);
            });
            return box.Bottom;
        }

        // 先在本地改数，连点时不会因为等游戏回传而跳回去
        void SetLocal(string who, bool alc, int v)
        {
            var st = Data.State;
            if (who == "player") { if (alc) st.PlayerAlc = v; else st.PlayerMax = v; }
            else { if (alc) st.EnemyAlc = v; else st.EnemyMax = v; }
            Invalidate();
        }
    }
}
