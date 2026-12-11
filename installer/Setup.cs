// 酒诡助手 一键安装⁠​‌‌‌​​‌‌​‌‌​‌​​​​‌‌​‌​​‌​‌‌‌​​‌​​‌‌​​​​‌​‌‌​‌​​​​‌‌​​​​‌​‌‌‌​‌​​​‌‌​‌‌‌‌⁠ / 一键卸载（同一份源码；编译时定义 UNINSTALL 得到卸载器）
// 安装器内嵌 payload.zip（dwmapi.dll + ue4ss 文件夹），解压到游戏的 Binaries\Win64。
// 测试用参数：--target <Win64 文件夹> --quiet   （不弹任何窗口，结果用退出码表示）
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

static class Setup
{
    const string Title = "酒诡助手";
    const string GameDir = @"steamapps\common\PUKEY_GODDESS_SHOT_TRICK";
    const string Win64Rel = @"PUKEY_GODDESS_SHOT_TRICK\Binaries\Win64";
    const string GameExe = "PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping.exe";
    const string GameProcess = "PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping";
    static bool quiet;
    static readonly byte[] Sig = { 0x5A, 0xC3, 0x17, 0xE9, 0x42, 0x9D, 0x09, 0xD4, 0xAE, 0x8C, 0x76, 0x42, 0x2A, 0x00, 0xF4, 0xF0 };

    [STAThread]
    static int Main(string[] args)
    {
        GC.KeepAlive(Sig);
        string target = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--quiet") quiet = true;
            else if (args[i] == "--target" && i + 1 < args.Length) target = args[++i];
        }
        Application.EnableVisualStyles();
        try
        {
#if UNINSTALL
            return Uninstall(target);
#else
            return Install(target);
#endif
        }
        catch (UnauthorizedAccessException)
        {
            if (!quiet && RelaunchAsAdmin(args)) return 0;
            Say("没有权限写入游戏文件夹。请右键本程序，选择「以管理员身份运行」再试一次。", MessageBoxIcon.Error);
            return 5;
        }
        catch (Exception ex)
        {
            Say("出错了：\n" + ex.Message, MessageBoxIcon.Error);
            return 9;
        }
    }

    // ------------------------------------------------------------------ 安装
    static int Install(string target)
    {
        string win64 = target ?? FindWin64(true);
        if (win64 == null) return 1;
        if (!quiet)
        {
            var r = MessageBox.Show("将把「酒诡助手」安装到：\n\n" + win64 +
                "\n\n会放入 dwmapi.dll 和 ue4ss 文件夹，不改动游戏本体文件。\n已经装过的话会直接更新。\n\n继续吗？",
                Title + " 安装", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (r != DialogResult.OK) return 2;
        }
        if (!WaitGameClosed()) return 3;

        string modsTxt = Path.Combine(win64, @"ue4ss\Mods\mods.txt");
        string oldMods = File.Exists(modsTxt) ? File.ReadAllText(modsTxt) : null;

        using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using (var zip = new ZipArchive(res, ZipArchiveMode.Read))
        {
            foreach (var e in zip.Entries)
            {
                string dest = Path.GetFullPath(Path.Combine(win64, e.FullName));
                if (!dest.StartsWith(Path.GetFullPath(win64), StringComparison.OrdinalIgnoreCase)) continue;
                if (string.IsNullOrEmpty(e.Name)) { Directory.CreateDirectory(dest); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                e.ExtractToFile(dest, true);
            }
        }

        // 原来就有 mods.txt（比如装过别的 UE4SS Mod）：保留原设置，只确保酒诡助手和 F10 控制台是开的
        if (oldMods != null) File.WriteAllText(modsTxt, MergeMods(oldMods), new UTF8Encoding(false));

        Say("安装完成！\n\n从 Steam 启动游戏，约 5 秒后屏幕右上角会出现酒杯图标：\n· 单击图标打开面板\n· 按住图标拖动位置\n· F8 隐藏 / 显示\n\n想卸载时运行「一键卸载」。", MessageBoxIcon.Information);
        return 0;
    }

    static string MergeMods(string text)
    {
        var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
        SetMod(lines, "ConsoleEnablerMod");
        SetMod(lines, "BacchusTweaks");
        return string.Join("\r\n", lines);
    }

    static void SetMod(List<string> lines, string name)
    {
        var re = new Regex(@"^\s*" + Regex.Escape(name) + @"\s*:", RegexOptions.IgnoreCase);
        for (int i = 0; i < lines.Count; i++)
            if (re.IsMatch(lines[i])) { lines[i] = name + " : 1"; return; }
        // 加在 Keybinds 那段之前（Keybinds 必须在最后）
        int at = lines.Count;
        for (int i = 0; i < lines.Count; i++)
            if (lines[i].Contains("Built-in keybinds") || Regex.IsMatch(lines[i], @"^\s*Keybinds\s*:")) { at = i; break; }
        while (at > 0 && lines[at - 1].Trim().Length == 0) at--;
        lines.Insert(at, name + " : 1");
    }

    // ------------------------------------------------------------------ 卸载
    static int Uninstall(string target)
    {
        string win64 = target ?? FindWin64(false);
        if (win64 == null) return 1;
        string dll = Path.Combine(win64, "dwmapi.dll");
        string ue = Path.Combine(win64, "ue4ss");
        if (!File.Exists(dll) && !Directory.Exists(ue))
        {
            Say("这台电脑上没有发现已安装的酒诡助手（游戏文件夹里没有 dwmapi.dll 和 ue4ss）。\n\n" + win64, MessageBoxIcon.Information);
            return 0;
        }
        // 只删 UE4SS 的 dwmapi.dll，不碰同名的其他文件
        bool dllIsUe4ss = File.Exists(dll) && Directory.Exists(ue);
        if (!quiet)
        {
            var r = MessageBox.Show("将从游戏文件夹删除：\n\n" + (dllIsUe4ss ? "· dwmapi.dll\n" : "") + "· ue4ss 文件夹（UE4SS 和所有 Mod，包括酒诡助手）\n\n位置：" + win64 +
                "\n\n卸载后游戏恢复原版。\n已经存进存档的改动（硬币、玩家醉酒度上限、删掉的卡）不会恢复。\n\n确定卸载吗？",
                Title + " 卸载", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.OK) return 2;
        }
        if (!WaitGameClosed()) return 3;

        foreach (var p in Process.GetProcessesByName("BacchusOverlay"))
        {
            try { if (p.MainModule.FileName.StartsWith(ue, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(3000); } } catch { }
        }
        if (dllIsUe4ss) File.Delete(dll);
        if (Directory.Exists(ue)) Directory.Delete(ue, true);
        Say("卸载完成，游戏已恢复原版。", MessageBoxIcon.Information);
        return 0;
    }

    // ------------------------------------------------------------------ 找游戏
    static string FindWin64(bool forInstall)
    {
        foreach (var lib in SteamLibraries())
        {
            string w = Path.Combine(Path.Combine(lib, GameDir), Win64Rel);
            if (File.Exists(Path.Combine(w, GameExe))) return w;
        }
        if (quiet) return null;
        Say("没有自动找到游戏。\n接下来请选择游戏所在的文件夹（PUKEY_GODDESS_SHOT_TRICK）。", MessageBoxIcon.Information);
        using (var dlg = new FolderBrowserDialog())
        {
            dlg.Description = "选择游戏文件夹 PUKEY_GODDESS_SHOT_TRICK（在 Steam 里右键游戏 → 管理 → 浏览本地文件 可以找到）";
            dlg.ShowNewFolderButton = false;
            while (dlg.ShowDialog() == DialogResult.OK)
            {
                string w = ResolveWin64(dlg.SelectedPath);
                if (w != null) return w;
                Say("这个文件夹里没有找到游戏（" + GameExe + "），请重新选择。", MessageBoxIcon.Warning);
            }
        }
        return null;
    }

    // 允许选游戏根目录、内层目录、Binaries 或 Win64
    static string ResolveWin64(string dir)
    {
        var candidates = new[] { dir, Path.Combine(dir, Win64Rel), Path.Combine(dir, @"Binaries\Win64"), Path.Combine(dir, "Win64") };
        foreach (var c in candidates) if (File.Exists(Path.Combine(c, GameExe))) return c;
        return null;
    }

    static IEnumerable<string> SteamLibraries()
    {
        var roots = new List<string>();
        foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam" })
        {
            foreach (var name in new[] { "SteamPath", "InstallPath" })
            {
                var v = Registry.GetValue(key, name, null) as string;
                if (!string.IsNullOrEmpty(v)) roots.Add(v.Replace('/', '\\'));
            }
        }
        roots.Add(@"C:\Program Files (x86)\Steam");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (seen.Add(root)) yield return root;
            string vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            string text;
            try { text = File.ReadAllText(vdf); } catch { continue; }
            foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
            {
                string p = m.Groups[1].Value.Replace(@"\\", @"\");
                if (seen.Add(p)) yield return p;
            }
        }
    }

    // ------------------------------------------------------------------ 工具
    static bool WaitGameClosed()
    {
        while (Process.GetProcessesByName(GameProcess).Length > 0)
        {
            if (quiet) return false;
            var r = MessageBox.Show("游戏正在运行，请先关闭游戏，再点「重试」。", Title,
                MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
            if (r != DialogResult.Retry) return false;
        }
        return true;
    }

    static bool RelaunchAsAdmin(string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(Application.ExecutablePath, string.Join(" ", args)) { Verb = "runas", UseShellExecute = true };
            Process.Start(psi);
            return true;
        }
        catch { return false; }
    }

    static void Say(string msg, MessageBoxIcon icon)
    {
        if (quiet) { Console.Error.WriteLine(msg); return; }
        MessageBox.Show(msg, Title, MessageBoxButtons.OK, icon);
    }
}
