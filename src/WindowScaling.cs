using System;
using System.IO;
using System.Security.Cryptography;

namespace MuramasaHorizontalPatch
{
    static class WindowScaling
    {
        // Fixed engine addresses require an exact game build.
        const string Game = "B3E1A721385E8CBA8535366946DB6DE7B80E103EDDD8ACE37D7E15738D485A55";
        const string Legacy = "48DB54CBEC70659403E6C32704AD3F8BE0BE16C03EA686D0C30A3D1E0823A97A";
        // Pre-cache build with a message-only D3D focus window. Still presents partial buffers as full frames.
        const string LegacyMessageWindow = "884F88CEEACA32A6EF0C9F173E418B685FC6F45A45D230ECC6C5C78BA6349328";
        const string Cached = "287DA281749F79AAECD83BD1D6473E2878688AF619ED5E293DF6CB8F0B306DF8";
        const string Preview = "E3009069889B56B6036E37C820316E694E87A86F1DEB535A70CE1F56D653730E";
        const string Fixed = "4CA75F03BA1580073743C9CB6DD7DF677D0497BE4F875B2113B99D34E83C15A2";

        internal static bool IsLegacy(string hash)
        {
            return hash == Legacy || hash == LegacyMessageWindow || hash == Cached || hash == Preview;
        }

        internal static bool NeedsUpgrade(string dir)
        {
            string path = Path.Combine(dir, "ddraw.dll");
            try
            {
                return File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0
                    && IsLegacy(HashFile(path));
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static string Hash(Stream stream)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        static string HashFile(string path)
        {
            using (var stream = File.OpenRead(path)) return Hash(stream);
        }

        public static int Configure(string dir, bool enable, out string message)
        {
            try
            {
                string dll = Path.Combine(dir, "ddraw.dll");
                string exe = Path.Combine(dir, "Muramasa_chs.exe");
                if (enable && (!File.Exists(exe) || HashFile(exe) != Game))
                {
                    message = "游戏程序版本未经验证，已跳过缩放。";
                    return 2;
                }
                using (var resource = typeof(WindowScaling).Assembly.GetManifestResourceStream("WindowScaling.dll"))
                {
                    string current = Hash(resource);
                    if (enable && current != Fixed)
                    {
                        message = "内置缩放插件校验失败，未安装。请重新下载正式版补丁。";
                        return 2;
                    }
                    string old = File.Exists(dll) ? HashFile(dll) : null;
                    if (old != null && ((old != Fixed && !IsLegacy(old))
                        || (File.GetAttributes(dll) & FileAttributes.ReparsePoint) != 0))
                    {
                        message = "已保留其他来源的 ddraw.dll，未更改缩放。";
                        return enable ? 2 : 0;
                    }
                    if (enable ? old == current : old == null)
                    {
                        message = enable ? "窗口缩放已是当前版本。" : "未安装窗口缩放。";
                        return 0;
                    }
                    Directory.CreateDirectory(Path.Combine(dir, "backup_vertical"));
                    string backup = Path.Combine(dir, "backup_vertical", "ddraw-" + Guid.NewGuid().ToString("N") + ".bak");
                    if (!enable)
                    {
                        File.Move(dll, backup);
                        message = "已停用窗口缩放，插件已移至 backup_vertical。";
                        return 0;
                    }
                    string temp = dll + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        resource.Position = 0;
                        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                            resource.CopyTo(output);
                        if (old == null) File.Move(temp, dll);
                        else File.Replace(temp, dll, backup);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                    message = old == null ? "已安装 16:9 窗口缩放。" : "已升级到新版缩放插件，旧版已备份至 backup_vertical。请重新启动游戏。";
                    return 0;
                }
            }
            catch (Exception ex)
            {
                message = "窗口缩放操作失败，请检查文件权限或占用情况。\n" + ex.Message;
                return 2;
            }
        }
    }
}
