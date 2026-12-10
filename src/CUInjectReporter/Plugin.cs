using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;

namespace CUInjectReporter
{
    /// <summary>
    /// 注入记录：插件被 BepInEx 创建时立即写一份「已加载 / 未加载 / 错误」报告，
    /// 3 秒后再刷新一次（等其它插件 Awake 完）。不依赖 Unity 消息循环，失败也不影响游戏。
    /// </summary>
    [BepInPlugin("cu.injectreporter", "注入记录 (Inject Reporter)", "1.3.0")]
    public class Plugin : BaseUnityPlugin
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("InjectReporter");
        private static Timer _timer;

        static Plugin()
        {
            Mark("static");
        }

        public Plugin()
        {
            Mark("ctor");
            try { WriteReport(RootDir(), "构造时"); }
            catch (Exception ex) { Mark("ctor-write-fail:" + ex.GetType().Name); }
            try { _timer = new Timer(OnTimer, null, 3000, Timeout.Infinite); }
            catch (Exception ex) { Mark("timer-fail:" + ex.GetType().Name); }
            SafeLog("注入记录已启动（1.3.0）");
        }

        private static void OnTimer(object state)
        {
            try { WriteReport(RootDir(), "3 秒后"); SafeLog("注入报告已刷新"); }
            catch (Exception ex) { Mark("timer-write-fail:" + ex.GetType().Name); }
            try { if (_timer != null) { _timer.Dispose(); _timer = null; } } catch { }
        }

        private static void Mark(string tag)
        {
            try
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "CUInjectReporter.trace.txt"),
                                   DateTime.Now.ToString("HH:mm:ss") + " " + tag + Environment.NewLine, new UTF8Encoding(false));
            }
            catch { }
        }

        private static void SafeLog(string msg)
        {
            try { Log.LogInfo(msg); } catch { }
        }

        private static string RootDir()
        {
            try
            {
                var p = Paths.BepInExRootPath;
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) return p;
            }
            catch { }
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BepInEx");
        }

        private static string GetPluginRoot(string root)
        {
            try
            {
                var p = Paths.PluginPath;
                if (!string.IsNullOrEmpty(p)) return p;
            }
            catch { }
            return Path.Combine(root, "plugins");
        }

        private static string BepInExVersionText(string root)
        {
            try
            {
                var p = Path.Combine(root, "core", "BepInEx.dll");
                if (File.Exists(p))
                {
                    var vi = FileVersionInfo.GetVersionInfo(p);
                    if (!string.IsNullOrEmpty(vi.FileVersion)) return vi.FileVersion;
                    if (!string.IsNullOrEmpty(vi.ProductVersion)) return vi.ProductVersion;
                }
            }
            catch { }
            return "?";
        }


        /// <summary>
        /// 判断一个 dll 是不是 BepInEx 插件：看它的元数据里有没有 BepInPlugin 特性名。
        /// 依赖库（LiteNetLib、opus 之类）不是插件，不能算进「未加载」。
        /// </summary>
        private static bool LooksLikePlugin(string path)
        {
            try
            {
                var bytes = System.IO.File.ReadAllBytes(path);
                var text = Encoding.UTF8.GetString(bytes);
                return text.IndexOf("BepInPlugin", StringComparison.Ordinal) >= 0;
            }
            catch { return false; }
        }
        private static void WriteReport(string root, string phase)
        {
            var pluginRoot = GetPluginRoot(root);

            var loaded = new List<PluginInfo>();
            try
            {
                foreach (var kv in Chainloader.PluginInfos)
                    if (kv.Value != null) loaded.Add(kv.Value);
            }
            catch (Exception ex)
            {
                // 集合正在被 Chainloader 改动时枚举会抛 InvalidOperationException，
                // 这时拿到的是半份数据，宁可不写，也别覆盖已有的完整报告。
                SafeLog("读取 PluginInfos 失败，本次跳过写报告：" + ex.Message);
                Mark("skip-partial-" + phase);
                return;
            }
            loaded.Sort((a, b) => string.Compare(
                a.Metadata == null ? "" : a.Metadata.Name,
                b.Metadata == null ? "" : b.Metadata.Name, StringComparison.OrdinalIgnoreCase));

            var loadedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pi in loaded)
            {
                try { if (!string.IsNullOrEmpty(pi.Location)) loadedPaths.Add(Path.GetFullPath(pi.Location)); }
                catch { }
            }

            var disk = new List<string>();
            try
            {
                if (Directory.Exists(pluginRoot))
                    foreach (var f2 in Directory.GetFiles(pluginRoot, "*.dll", SearchOption.AllDirectories))
                        if (LooksLikePlugin(f2)) disk.Add(f2);
            }
            catch { }

            var unloaded = new List<string>();
            foreach (var f in disk)
            {
                try { if (!loadedPaths.Contains(Path.GetFullPath(f))) unloaded.Add(f); }
                catch { unloaded.Add(f); }
            }

            var errors = new List<string>();
            try
            {
                var logFile = Path.Combine(root, "LogOutput.log");
                if (File.Exists(logFile))
                {
                    var lines = File.ReadAllLines(logFile, Encoding.UTF8);
                    for (int i = Math.Max(0, lines.Length - 400); i < lines.Length; i++)
                    {
                        var l = (lines[i] ?? "").Trim();
                        if (l.Length == 0) continue;
                        if (l.IndexOf("[Error", StringComparison.OrdinalIgnoreCase) >= 0
                            || l.IndexOf("[Fatal", StringComparison.OrdinalIgnoreCase) >= 0
                            || l.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0
                            || l.IndexOf("Failed to load", StringComparison.OrdinalIgnoreCase) >= 0
                            || l.IndexOf("is missing", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (errors.Count < 40) errors.Add(l);
                        }
                    }
                }
            }
            catch { }

            var sb = new StringBuilder();
            sb.AppendLine("# CU 注入记录（由 BepInEx 插件自动生成，进一次游戏更新一次）");
            sb.AppendLine("# 时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "（" + phase + "）");
            sb.AppendLine("# BepInEx：" + BepInExVersionText(root));
            sb.AppendLine("# 插件目录：" + pluginRoot);
            sb.AppendLine("# 已加载：" + loaded.Count + "    未加载：" + unloaded.Count + "    错误行：" + errors.Count);
            sb.AppendLine("# 统计口径：只算带 BepInPlugin 特性的插件 dll，依赖库不计");
            sb.AppendLine("# 说明：只统计真正的 BepInEx 插件；依赖库（如 LiteNetLib）不计入");
            sb.AppendLine();
            sb.AppendLine("=== 已加载（" + loaded.Count + "） ===");
            foreach (var pi in loaded)
            {
                string nm = "?", ver = "?", gid = "?";
                try
                {
                    if (pi.Metadata != null)
                    {
                        nm = pi.Metadata.Name ?? "?";
                        if (pi.Metadata.Version != null) ver = pi.Metadata.Version.ToString();
                        gid = pi.Metadata.GUID ?? "?";
                    }
                }
                catch { }
                sb.AppendLine("L|" + nm + "|" + ver + "|" + gid + "|" + (pi.Location ?? ""));
            }
            sb.AppendLine();
            sb.AppendLine("=== 有文件但没被加载（" + unloaded.Count + "） ===");
            if (unloaded.Count == 0) sb.AppendLine("（无）");
            else foreach (var f in unloaded) sb.AppendLine("U|" + f);
            sb.AppendLine();
            sb.AppendLine("=== 日志里的错误/异常（" + errors.Count + "） ===");
            if (errors.Count == 0) sb.AppendLine("（无）");
            else foreach (var e in errors) sb.AppendLine("E|" + e);

            // 先写临时文件再替换：安装器可能在另一个进程里正好读这份报告
            var target = Path.Combine(root, "InjectReport.txt");
            var tmp = target + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(target))
            {
                try { File.Replace(tmp, target, null); }
                catch { File.Copy(tmp, target, true); try { File.Delete(tmp); } catch { } }
            }
            else
            {
                File.Move(tmp, target);
            }
            Mark("report-" + phase + "-" + loaded.Count + "/" + unloaded.Count);
        }
    }
}
