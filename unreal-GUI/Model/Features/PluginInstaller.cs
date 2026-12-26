using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using unreal_GUI.Model.Basic;

namespace unreal_GUI.Model.Features
{
    /// <summary>
    /// 插件自动安装结果
    /// </summary>
    public class PluginInstallResult
    {
        /// <summary>
        /// 是否安装成功
        /// </summary>
        public bool Success { get; init; }

        /// <summary>
        /// 是否因为找不到对应引擎版本而失败
        /// </summary>
        public bool VersionMismatch { get; init; }

        /// <summary>
        /// 插件文件夹名称
        /// </summary>
        public string PluginName { get; init; } = string.Empty;

        /// <summary>
        /// 安装目标路径
        /// </summary>
        public string DestinationPath { get; init; } = string.Empty;

        /// <summary>
        /// 提示信息
        /// </summary>
        public string Message { get; init; } = string.Empty;
    }

    /// <summary>
    /// 将插件压缩包解压并安装到对应版本的引擎 Marketplace 目录
    /// </summary>
    public static class PluginInstaller
    {
        /// <summary>
        /// 插件运行所需的必要目录，其余目录（如 Intermediate、Saved）不会复制
        /// </summary>
        private static readonly string[] NecessaryDirectories =
        [
            "Binaries", "Resources", "Source", "Config", "Content", "Shaders"
        ];

        /// <summary>
        /// 必要文件扩展名（插件根目录下）
        /// </summary>
        private static readonly string[] NecessaryExtensions = [".uplugin", ".upluginmanifest"];

        /// <summary>
        /// 解压压缩包，识别插件根目录与引擎版本，并安装到对应引擎的 Marketplace 目录
        /// </summary>
        /// <param name="archivePath">插件压缩包路径</param>
        /// <param name="engines">已配置的引擎列表</param>
        public static async Task<PluginInstallResult> InstallAsync(string archivePath, IEnumerable<EngineInfo> engines)
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "UnrealGUI", "PluginInstall", Guid.NewGuid().ToString("N"));

            try
            {
                if (!File.Exists(archivePath))
                {
                    return Fail("压缩包不存在");
                }

                Directory.CreateDirectory(tempDir);

                // 使用 7za.exe 解压到临时目录
                CompressResult extractResult = await CompressCore.ExtractArchiveAsync(archivePath, tempDir);
                if (!extractResult.Success)
                {
                    return Fail(extractResult.ErrorMessage);
                }

                // 插件根目录 = 包含 .uplugin 文件的目录
                var upluginPath = Directory.EnumerateFiles(tempDir, "*.uplugin", SearchOption.AllDirectories).FirstOrDefault();
                if (upluginPath is null)
                {
                    return Fail("压缩包中未找到 .uplugin 文件，不是有效的插件压缩包");
                }

                var pluginRoot = Path.GetDirectoryName(upluginPath)!;
                var pluginName = Path.GetFileName(pluginRoot);

                // 压缩包把 .uplugin 直接放在根目录时，用 .uplugin 文件名作为插件文件夹名
                if (string.Equals(pluginRoot, tempDir, StringComparison.OrdinalIgnoreCase))
                {
                    pluginName = Path.GetFileNameWithoutExtension(upluginPath);
                }

                // 优先读取 .uplugin 中的 EngineVersion，读取失败时从压缩包名（如【5.7】）解析
                var pluginVersion = ReadEngineVersion(upluginPath) ?? ParseVersionFromArchiveName(archivePath);
                if (string.IsNullOrWhiteSpace(pluginVersion))
                {
                    return Fail("无法识别插件对应的引擎版本，请确认压缩包是否为对应版本的插件");
                }

                var engineList = engines as IList<EngineInfo> ?? engines.ToList();

                // 未配置任何引擎
                if (engineList.Count == 0)
                {
                    return new PluginInstallResult
                    {
                        PluginName = pluginName,
                        VersionMismatch = true,
                        Message = $"未配置任何引擎，无法安装 UE {NormalizeVersion(pluginVersion)} 版本的插件，请先在设置页添加引擎路径。"
                    };
                }

                // 查找版本匹配的引擎
                var targetEngine = engineList.FirstOrDefault(e => IsVersionMatch(e.Version, pluginVersion));
                if (targetEngine is null)
                {
                    return new PluginInstallResult
                    {
                        PluginName = pluginName,
                        VersionMismatch = true,
                        Message = $"未找到 UE {NormalizeVersion(pluginVersion)} 版本的引擎，插件版本不对应，需要自行编译后才能使用。"
                    };
                }

                // 安装到 Engine/Plugins/Marketplace/<插件根目录名>
                var marketplaceDir = Path.Combine(targetEngine.Path, "Engine", "Plugins", "Marketplace");
                Directory.CreateDirectory(marketplaceDir);

                var destination = Path.Combine(marketplaceDir, pluginName);
                if (Directory.Exists(destination))
                {
                    Directory.Delete(destination, true);
                }

                CopyNecessaryFiles(pluginRoot, destination);

                return new PluginInstallResult
                {
                    Success = true,
                    PluginName = pluginName,
                    DestinationPath = destination,
                    Message = $"已将插件 {pluginName} 安装到 UE {targetEngine.Version} 的 Marketplace 目录"
                };
            }
            catch (Exception ex)
            {
                return Fail($"安装插件失败：{ex.Message}");
            }
            finally
            {
                // 清理临时解压目录
                try
                {
                    if (Directory.Exists(tempDir))
                    {
                        Directory.Delete(tempDir, true);
                    }
                }
                catch
                {
                    // 临时目录清理失败不影响安装结果
                }
            }
        }

        /// <summary>
        /// 只复制插件运行必需的文件与目录，其余文件（说明、网址快捷方式、Intermediate 等）丢弃
        /// </summary>
        private static void CopyNecessaryFiles(string sourceRoot, string destination)
        {
            Directory.CreateDirectory(destination);

            foreach (var dirName in NecessaryDirectories)
            {
                var sourceDir = Path.Combine(sourceRoot, dirName);
                if (Directory.Exists(sourceDir))
                {
                    CopyDirectory(sourceDir, Path.Combine(destination, dirName));
                }
            }

            foreach (var file in Directory.EnumerateFiles(sourceRoot))
            {
                if (NecessaryExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                {
                    File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
                }
            }
        }

        private static void CopyDirectory(string sourceDir, string destinationDir)
        {
            Directory.CreateDirectory(destinationDir);

            foreach (var file in Directory.EnumerateFiles(sourceDir))
            {
                File.Copy(file, Path.Combine(destinationDir, Path.GetFileName(file)), true);
            }

            foreach (var dir in Directory.EnumerateDirectories(sourceDir))
            {
                CopyDirectory(dir, Path.Combine(destinationDir, Path.GetFileName(dir)));
            }
        }

        /// <summary>
        /// 读取 .uplugin 中的 EngineVersion
        /// </summary>
        private static string? ReadEngineVersion(string upluginPath)
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(upluginPath));
                if (document.RootElement.TryGetProperty("EngineVersion", out var version))
                {
                    return version.GetString();
                }
            }
            catch
            {
                // 解析失败时回退到压缩包名解析
            }

            return null;
        }

        /// <summary>
        /// 从压缩包名称解析版本号，例如“【5.7】Tick Optimization Toolkit v1.5.0”中的 5.7
        /// </summary>
        private static string? ParseVersionFromArchiveName(string archivePath)
        {
            var name = Path.GetFileName(archivePath);

            var match = Regex.Match(name, @"【(\d+\.\d+)】");
            if (!match.Success)
            {
                match = Regex.Match(name, @"UE[ _]?(\d+\.\d+)", RegexOptions.IgnoreCase);
            }

            return match.Success ? match.Groups[1].Value : null;
        }

        /// <summary>
        /// 将版本号归一化为主版本.次版本（如 5.7.0 -> 5.7）
        /// </summary>
        private static string NormalizeVersion(string? version)
        {
            if (string.IsNullOrWhiteSpace(version))
            {
                return string.Empty;
            }

            var match = Regex.Match(version, @"(\d+)\.(\d+)");
            return match.Success ? $"{match.Groups[1].Value}.{match.Groups[2].Value}" : version.Trim();
        }

        private static bool IsVersionMatch(string? engineVersion, string pluginVersion)
        {
            var normalizedEngine = NormalizeVersion(engineVersion);
            var normalizedPlugin = NormalizeVersion(pluginVersion);
            return normalizedEngine.Length > 0 && normalizedEngine == normalizedPlugin;
        }

        private static PluginInstallResult Fail(string message) => new() { Message = message };
    }
}
