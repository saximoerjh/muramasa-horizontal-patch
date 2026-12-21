using System;
using System.IO;
using System.Diagnostics;
using Janen = MuramasaJanenHorizontalPatch.PatchEngine;

namespace MuramasaHorizontalPatch
{
    enum Edition { Auto, Main, FD }

    static class Game
    {
        public static string[] Names(Edition e)
        {
            return e == Edition.FD ? new[] { "MuramasaAD_cn", "MuramasaAD" }
                                   : new[] { "Muramasa_chs", "Muramasa" };
        }

        public static bool Running(Edition e, string isolatedDir = null)
        {
            foreach (string name in Names(e))
            foreach (var process in Process.GetProcessesByName(name))
            using (process)
            {
                // Save conversion affects shared AppData even for different installs.
                if (isolatedDir == null) return true;
                try
                {
                    string path = Path.GetFullPath(Path.Combine(isolatedDir, name + ".exe"));
                    if (string.Equals(process.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch (System.ComponentModel.Win32Exception) { return true; }
                catch (InvalidOperationException) { return true; }
            }
            return false;
        }

        public static bool HasCore(string dir)
        {
            return !string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir)
                && File.Exists(Path.Combine(dir, "nss.npa")) && File.Exists(Path.Combine(dir, "cg.npa"));
        }

        public static Edition Resolve(string dir, Edition choice, out string message)
        {
            message = "请选择含 nss.npa 和 cg.npa 的游戏目录";
            if (!HasCore(dir)) return Edition.Auto;
            Func<string,bool> has = name => File.Exists(Path.Combine(dir, name));
            bool main = Array.Exists(Names(Edition.Main), n => has(n + ".exe"));
            bool fd = Array.Exists(Names(Edition.FD), n => has(n + ".exe"));
            long size = new FileInfo(Path.Combine(dir, "cg.npa")).Length;
            // cg.npa is unchanged by both engines, unlike nss and cg2.
            Edition archive = size == 1308328684 ? Edition.Main :
                              size == 1402084625 ? Edition.FD : Edition.Auto;
            Edition exe = main == fd ? Edition.Auto : main ? Edition.Main : Edition.FD;
            Edition target = choice;
            if (target == Edition.Auto)
            {
                message = "版本特征冲突，请核对目录并手动选择";
                if ((main && fd) || (archive != Edition.Auto && exe != Edition.Auto && archive != exe))
                    return Edition.Auto;
                target = archive != Edition.Auto ? archive : exe;
                if (target == Edition.Auto)
                {
                    string name = new DirectoryInfo(dir).Name.ToLowerInvariant();
                    bool extra = name.Contains("邪念") || name.Contains("janen") || name.Contains("muramasaad")
                              || System.Text.RegularExpressions.Regex.IsMatch(name, @"(^|[^a-z])fd([^a-z]|$)");
                    bool baseGame = name.Contains("本篇") || name.Contains("村正") || name.Contains("muramasa");
                    bool mainFiles = has("sound2.npa") && has("voice2.npa");
                    bool fdFiles = has("qrtool.dll") && has("SdActi.exe");
                    if (mainFiles && !fdFiles && baseGame && !extra) target = Edition.Main;
                    if (fdFiles && !mainFiles && extra) target = Edition.FD;
                }
            }
            message = "无法识别版本，请手动选择";
            if (target == Edition.Auto) return target;
            message = "选择与游戏文件不符，请核对版本";
            if ((archive != Edition.Auto && archive != target) ||
                (archive == Edition.Auto && exe != Edition.Auto && exe != target)) return Edition.Auto;
            message = "本篇目录缺少 cg2.npa";
            if (target == Edition.Main && !has("cg2.npa")) return Edition.Auto;
            message = target == Edition.Main ? "本篇" : "邪念篇（FD）";
            return target;
        }

        public static int Run(Edition edition, string dir, bool apply, bool saves, string root,
                              bool scaling, Action<string> log, out string result)
        {
            if (edition == Edition.Auto) throw new InvalidOperationException("请先确定版本");
            if (Running(edition, saves ? null : dir)) throw new InvalidOperationException("请先关闭游戏。");
            if (edition == Edition.FD)
            {
                if (scaling) throw new InvalidOperationException("窗口缩放仅支持本篇");
                if (apply) Janen.ApplyPatch(dir, saves, root, log);
                else Janen.RestoreVertical(dir, saves, root, log);
                result = "邪念篇处理完成。";
                return 0;
            }
            if (apply) PatchEngine.ApplyPatch(dir, saves, root, log);
            else PatchEngine.RestoreVertical(dir, saves, root, log);
            return WindowScaling.Configure(dir, apply && scaling, out result);
        }
    }
}
