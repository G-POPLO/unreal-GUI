using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace unreal_GUI.Model.Basic
{
    /// <summary>
    /// 压缩/解压操作结果
    /// </summary>
    /// <param name="Success">是否成功</param>
    /// <param name="ExitCode">7za.exe 退出代码（未启动进程时为 -1）</param>
    /// <param name="ErrorMessage">失败时的错误信息</param>
    public readonly record struct CompressResult(bool Success, int ExitCode, string ErrorMessage)
    {
        public static CompressResult Ok() => new(true, 0, string.Empty);

        public static CompressResult Fail(string errorMessage, int exitCode = -1) => new(false, exitCode, errorMessage);
    }

    public class CompressCore
    {
        private static readonly string AppFolderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App");
        private static readonly string SevenZipExePath = Path.Combine(AppFolderPath, "7za.exe");

        /// <summary>
        /// 运行 7za.exe
        /// </summary>
        /// <param name="arguments">命令行参数</param>
        /// <param name="workingDirectory">工作目录</param>
        /// <param name="captureOutput">是否捕获输出（false 时显示控制台窗口并直接输出到窗口）</param>
        /// <returns>退出代码、标准输出、标准错误</returns>
        private static async Task<(int ExitCode, string Output, string Error)> Run7zaAsync(string arguments, string workingDirectory, bool captureOutput)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = SevenZipExePath,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = captureOutput,
                RedirectStandardOutput = captureOutput,
                RedirectStandardError = captureOutput
            };

            if (captureOutput)
            {
                startInfo.StandardOutputEncoding = Encoding.UTF8;
                startInfo.StandardErrorEncoding = Encoding.UTF8;
            }

            using var process = new Process { StartInfo = startInfo };
            process.Start();

            if (!captureOutput)
            {
                await process.WaitForExitAsync();
                return (process.ExitCode, string.Empty, string.Empty);
            }

            // 并发读取 stdout/stderr，避免其中一个管道被写满导致子进程阻塞
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync());

            return (process.ExitCode, await outputTask, await errorTask);
        }

        /// <summary>
        /// 将 7za.exe 退出代码转换为错误信息
        /// </summary>
        private static string GetExitCodeMessage(int exitCode, string action = "压缩") => exitCode switch
        {
            1 => $"警告：一些文件可能没有被{action}或损坏",
            2 => $"出现错误，请检查压缩文件是否被程序占用，请关闭所有的占用程序后再进行{action}",
            7 => "命令行语法错误",
            8 => "内存不足",
            255 => "用户停止操作",
            _ => $"未知错误，退出代码: {exitCode}"
        };

        /// <summary>
        /// 使用7za.exe解压文件
        /// </summary>
        /// <param name="archivePath">压缩文件路径</param>
        /// <param name="extractPath">解压目标路径</param>
        /// <returns>解压结果</returns>
        public static async Task<CompressResult> ExtractArchiveAsync(string archivePath, string extractPath)
        {
            try
            {
                // 确保目标目录存在
                Directory.CreateDirectory(extractPath);

                // x 表示解压文件，-o 表示输出目录，-y 表示所有确认都回答是
                string arguments = $"x \"{archivePath}\" -o\"{extractPath}\" -y -sccUTF-8";

                var (exitCode, output, error) = await Run7zaAsync(arguments, AppDomain.CurrentDomain.BaseDirectory, captureOutput: true);
                if (exitCode != 0)
                {
                    return CompressResult.Fail($"解压失败：{GetExitCodeMessage(exitCode, "解压")}\n输出: {output}\n错误: {error}", exitCode);
                }

                return CompressResult.Ok();
            }
            catch (Exception ex)
            {
                return CompressResult.Fail($"解压失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 使用7za.exe压缩文件或目录
        /// </summary>
        /// <param name="projectPath">要压缩的文件或目录路径</param>
        /// <param name="outputArchivePath">输出压缩文件路径</param>
        /// <param name="compressionLevel">压缩级别（0-9，默认5）</param>
        /// <param name="solidCompress">是否启用固实压缩</param>
        /// <param name="filter">是否启用文件过滤器</param>
        /// <returns>压缩结果</returns>
        public static async Task<CompressResult> CompressFilesAsync(string projectPath, string outputArchivePath, int compressionLevel = 5, bool solidCompress = true, bool filter = true)
        {
            try
            {
                // 验证输入路径
                if (string.IsNullOrWhiteSpace(projectPath))
                {
                    return CompressResult.Fail("没有要压缩的文件或目录");
                }

                if (!Directory.Exists(projectPath))
                {
                    return CompressResult.Fail($"项目目录不存在: {projectPath}");
                }

                // 确保输出目录存在
                string outputDirectory = Path.GetDirectoryName(outputArchivePath);
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    Directory.CreateDirectory(outputDirectory);
                }

                // 覆盖语义：先删除旧压缩包，避免 7za 的 a 命令把项目中已删除的旧文件继续保留在包内
                if (File.Exists(outputArchivePath))
                {
                    File.Delete(outputArchivePath);
                }

                // 构建7za.exe的命令行参数
                // a 表示添加到压缩文件
                // -t 表示压缩格式
                // -mx 表示压缩级别
                // -y 表示所有确认都回答是
                var argumentsBuilder = new StringBuilder();
                string compressionFormat = "7z";
                argumentsBuilder.Append($"a -t{compressionFormat} -mx{compressionLevel} -y -bsp1 -bb0 -ms={(solidCompress ? "on" : "off")} ");

                // 根据过滤设置添加包含和排除规则
                if (filter)
                {
                    // 使用包含和排除规则压缩项目（工作目录为项目根目录，未指定文件时 7za 默认处理 "*"）
                    argumentsBuilder.Append($"-w\"{projectPath}\" ");
                    argumentsBuilder.Append(@"-ir!Config\* ");
                    argumentsBuilder.Append(@"-ir!Content\* ");
                    argumentsBuilder.Append(@"-ir!Plugins\* ");
                    argumentsBuilder.Append(@"-ir!Source\* ");
                    argumentsBuilder.Append(@"-ir!*.uproject ");
                    // 排除的目录
                    argumentsBuilder.Append(@"-xr!Plugins\*\Intermediate\* ");
                    argumentsBuilder.Append(@"-xr!Plugins\*\Binaries\* ");
                }

                // 7za 语法：<archive_name> [<file_names>...]，压缩包路径必须位于文件名之前
                argumentsBuilder.Append($"\"{outputArchivePath}\" ");

                if (!filter)
                {
                    // 不使用过滤器：以项目根目录为工作目录打包全部内容，与过滤模式保持一致的包内相对结构
                    argumentsBuilder.Append("\"*\"");
                }

                var (exitCode, _, _) = await Run7zaAsync(argumentsBuilder.ToString(), projectPath, captureOutput: false);
                if (exitCode != 0)
                {
                    return CompressResult.Fail($"压缩失败：{GetExitCodeMessage(exitCode)}", exitCode);
                }

                return CompressResult.Ok();
            }
            catch (Exception ex)
            {
                return CompressResult.Fail($"压缩失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 检查压缩包是否为固实压缩
        /// </summary>
        /// <param name="archivePath">压缩包路径</param>
        /// <returns>true 为固实压缩，false 为非固实压缩，null 为检测失败</returns>
        public static async Task<bool?> IsSolidArchiveAsync(string archivePath)
        {
            try
            {
                // 构建命令获取压缩包信息
                string arguments = $"l -slt -sccUTF-8 \"{archivePath}\"";

                var (exitCode, output, _) = await Run7zaAsync(arguments, AppFolderPath, captureOutput: true);
                if (exitCode != 0)
                {
                    return null;
                }

                // 在输出中查找固实压缩标识
                return output.Contains("Solid = +");
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 使用7za.exe更新压缩包（增量更新）
        /// </summary>
        /// <param name="projectPath">要压缩的项目目录路径</param>
        /// <param name="targetArchivePath">要更新的压缩包路径</param>
        /// <param name="compressionLevel">压缩级别（0-9，默认5）</param>
        /// <param name="filter">是否启用文件过滤器</param>
        /// <returns>更新结果</returns>
        public static async Task<CompressResult> UpdateArchiveAsync(string projectPath, string targetArchivePath, int compressionLevel = 5, bool filter = true)
        {
            try
            {
                // 验证项目目录
                if (string.IsNullOrWhiteSpace(projectPath))
                {
                    return CompressResult.Fail("没有要压缩的项目目录");
                }

                // 验证项目目录存在
                if (!Directory.Exists(projectPath))
                {
                    return CompressResult.Fail($"项目目录不存在: {projectPath}");
                }

                // 检查目标压缩包是否存在
                if (!File.Exists(targetArchivePath))
                {
                    return CompressResult.Fail("要更新的压缩包不存在");
                }

                // 检查目标压缩包是否为固实压缩
                bool? isSolid = await IsSolidArchiveAsync(targetArchivePath);
                if (isSolid is null)
                {
                    return CompressResult.Fail("无法读取压缩包信息，请确认压缩包未被占用且格式正确");
                }
                if (isSolid == true)
                {
                    return CompressResult.Fail("无法更新固实压缩的压缩包，请重新创建压缩包或取消固实压缩");
                }

                // 构建7za.exe的命令行参数
                var argumentsBuilder = new StringBuilder();

                // 根据过滤设置构建不同的参数
                if (filter)
                {
                    // 启用过滤器：使用相对路径
                    // 关于这方面的内容请参考：https://documentation.help/7-Zip/update1.htm
                    argumentsBuilder.Append($"u \"{targetArchivePath}\" -up1q0r2x1y2z1w2 -mx{compressionLevel} -y -ms=off ");
                    argumentsBuilder.Append("-ir!Config\\* ");
                    argumentsBuilder.Append("-ir!Content\\* ");
                    argumentsBuilder.Append("-ir!Plugins\\* ");
                    argumentsBuilder.Append("-ir!Source\\* ");
                    argumentsBuilder.Append("-ir!*.uproject ");
                    // 排除的目录
                    argumentsBuilder.Append("-xr!Plugins\\*\\Intermediate\\* ");
                    argumentsBuilder.Append("-xr!Plugins\\*\\Binaries\\* ");
                }
                else
                {
                    // 不使用过滤器，更新整个项目目录
                    argumentsBuilder.Append($"u \"{targetArchivePath}\" -up1q0r2x1y2z1w2 -mx{compressionLevel} -y -ms=off \"*\" ");
                }

                // 工作目录设置为项目目录
                var (exitCode, _, _) = await Run7zaAsync(argumentsBuilder.ToString(), projectPath, captureOutput: false);
                if (exitCode != 0)
                {
                    return CompressResult.Fail($"增量更新失败：{GetExitCodeMessage(exitCode, "更新")}", exitCode);
                }

                return CompressResult.Ok();
            }
            catch (Exception ex)
            {
                return CompressResult.Fail($"增量更新失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 智能压缩：对Textures文件夹使用存储模式，其他文件使用高压缩率
        /// </summary>
        /// <param name="projectPath">要压缩的项目目录路径</param>
        /// <param name="outputArchivePath">输出压缩文件路径</param>
        /// <param name="compressionLevel">压缩级别（0-9）</param>
        /// <param name="solidCompress">是否启用固实压缩</param>
        /// <param name="filter">是否启用文件过滤器</param>
        /// <returns>压缩结果</returns>
        public static async Task<CompressResult> SmartCompressAsync(string projectPath, string outputArchivePath, int compressionLevel = 5, bool solidCompress = true, bool filter = true)
        {
            // 临时清单放在系统临时目录，避免污染用户项目目录
            string listBasePath = Path.Combine(Path.GetTempPath(), $"unreal-gui_{Guid.NewGuid():N}");
            string filesCompressPath = $"{listBasePath}_compress.txt";
            string filesStorePath = $"{listBasePath}_store.txt";

            try
            {
                if (string.IsNullOrWhiteSpace(projectPath))
                {
                    return CompressResult.Fail("没有要压缩的项目目录");
                }

                if (!Directory.Exists(projectPath))
                {
                    return CompressResult.Fail($"项目目录不存在: {projectPath}");
                }

                string outputDirectory = Path.GetDirectoryName(outputArchivePath);
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    Directory.CreateDirectory(outputDirectory);
                }

                // 覆盖语义：先删除旧压缩包，避免 7za 的 a 命令把项目中已删除的旧文件继续保留在包内
                if (File.Exists(outputArchivePath))
                {
                    File.Delete(outputArchivePath);
                }

                string contentPath = Path.Combine(projectPath, "Content");

                try
                {
                    GenerateFileLists(projectPath, contentPath, outputArchivePath, filesCompressPath, filesStorePath, filter);

                    bool hasCompressFiles = File.Exists(filesCompressPath) && new FileInfo(filesCompressPath).Length > 0;
                    bool hasStoreFiles = File.Exists(filesStorePath) && new FileInfo(filesStorePath).Length > 0;

                    if (!hasCompressFiles && !hasStoreFiles)
                    {
                        return CompressResult.Fail("没有找到要压缩的文件");
                    }

                    if (hasCompressFiles)
                    {
                        CompressResult compressResult = await CompressWithFileListAsync(projectPath, outputArchivePath, filesCompressPath, compressionLevel, solidCompress);
                        if (!compressResult.Success)
                        {
                            return compressResult;
                        }
                    }

                    if (hasStoreFiles)
                    {
                        // Textures 等已压缩文件使用存储模式（-mx0）追加到同一个压缩包
                        CompressResult storeResult = await CompressWithFileListAsync(projectPath, outputArchivePath, filesStorePath, 0, false);
                        if (!storeResult.Success)
                        {
                            return storeResult;
                        }
                    }

                    return CompressResult.Ok();
                }
                finally
                {
                    if (File.Exists(filesCompressPath)) File.Delete(filesCompressPath);
                    if (File.Exists(filesStorePath)) File.Delete(filesStorePath);
                }
            }
            catch (Exception ex)
            {
                return CompressResult.Fail($"智能压缩失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 生成待压缩文件清单：Textures 目录下的文件分流到“仅存储”清单，其余文件进入“高压缩”清单
        /// </summary>
        private static void GenerateFileLists(string projectPath, string contentPath, string outputArchivePath, string filesCompressPath, string filesStorePath, bool filter)
        {
            List<string> compressFiles = [];
            List<string> storeFiles = [];

            string fullOutputArchivePath = Path.GetFullPath(outputArchivePath);

            void AddFile(string filePath, bool splitByTextures)
            {
                // 输出压缩包位于项目目录内时需要排除，避免把正在写入的压缩包自身打进包
                if (string.Equals(Path.GetFullPath(filePath), fullOutputArchivePath, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                string relativePath = Path.GetRelativePath(projectPath, filePath);
                if (splitByTextures && IsUnderTextures(relativePath))
                {
                    storeFiles.Add(relativePath);
                }
                else
                {
                    compressFiles.Add(relativePath);
                }
            }

            void AddDirectoryFiles(string directoryPath, bool splitByTextures, Func<string, bool>? exclude = null)
            {
                if (!Directory.Exists(directoryPath))
                {
                    return;
                }

                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true
                };

                foreach (string filePath in Directory.EnumerateFiles(directoryPath, "*", options))
                {
                    if (exclude is null || !exclude(filePath))
                    {
                        AddFile(filePath, splitByTextures);
                    }
                }
            }

            if (filter)
            {
                // 启用过滤器：仅收集必要目录（Plugins 排除 Intermediate 与 Binaries）
                AddDirectoryFiles(Path.Combine(projectPath, "Config"), splitByTextures: false);
                AddDirectoryFiles(Path.Combine(projectPath, "Source"), splitByTextures: false);
                AddDirectoryFiles(Path.Combine(projectPath, "Plugins"), splitByTextures: false,
                    exclude: filePath => IsUnderPluginsBuildOutput(Path.GetRelativePath(projectPath, filePath)));
                AddDirectoryFiles(contentPath, splitByTextures: true);

                // 收集项目根目录下的 .uproject 文件
                foreach (string filePath in Directory.EnumerateFiles(projectPath, "*.uproject", SearchOption.TopDirectoryOnly))
                {
                    AddFile(filePath, splitByTextures: false);
                }
            }
            else
            {
                // 未启用过滤器：收集整个项目目录，仅按文件是否位于 Textures 目录下分流
                AddDirectoryFiles(projectPath, splitByTextures: true);
            }

            // 清单内为相对项目根目录的路径，7za 使用 -scsUTF-8 读取
            File.WriteAllLines(filesCompressPath, compressFiles, new UTF8Encoding(false));
            File.WriteAllLines(filesStorePath, storeFiles, new UTF8Encoding(false));
        }

        /// <summary>
        /// 判断相对路径是否位于任意层级的 Textures 目录下
        /// </summary>
        private static bool IsUnderTextures(string relativePath)
        {
            string[] segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return segments.Length > 1 && segments[..^1].Any(segment =>
                segment.Equals("Textures", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 判断相对路径是否位于 Plugins 下任意层级的 Intermediate / Binaries 目录中
        /// </summary>
        private static bool IsUnderPluginsBuildOutput(string relativePath)
        {
            string[] segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (segments.Length < 3 || !segments[0].Equals("Plugins", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return segments[1..^1].Any(segment =>
                segment.Equals("Intermediate", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("Binaries", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 使用文件列表进行压缩
        /// </summary>
        private static async Task<CompressResult> CompressWithFileListAsync(string projectPath, string outputArchivePath, string fileListPath, int compressionLevel, bool solidCompress)
        {
            var argumentsBuilder = new StringBuilder();
            argumentsBuilder.Append($"a -t7z -mx{compressionLevel} -y -bsp1 -bb0 -ms={(solidCompress ? "on" : "off")} -scsUTF-8 ");
            argumentsBuilder.Append($"\"{outputArchivePath}\" ");
            argumentsBuilder.Append($"@\"{fileListPath}\"");

            var (exitCode, _, _) = await Run7zaAsync(argumentsBuilder.ToString(), projectPath, captureOutput: false);
            if (exitCode != 0)
            {
                return CompressResult.Fail($"压缩失败：{GetExitCodeMessage(exitCode)}", exitCode);
            }

            return CompressResult.Ok();
        }
    }
}
