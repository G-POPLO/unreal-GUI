using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using unreal_GUI.Model;
using unreal_GUI.Model.Basic;
using unreal_GUI.Model.Features;

namespace unreal_GUI.ViewModel
{
    public partial class QuickAccessViewModel : ObservableObject
    {
        private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".7z", ".zip", ".rar", ".tar", ".gz", ".bz2", ".xz"
        };

        [ObservableProperty]
        public partial ObservableCollection<object> Engines { get; set; } = [];

        [ObservableProperty]
        public partial ObservableCollection<object> CustomButtons { get; set; } = [];

        /// <summary>
        /// 拖拽识别到的压缩包完整路径
        /// </summary>
        [ObservableProperty]
        public partial string? ArchivePath { get; set; }

        /// <summary>
        /// 压缩包文件名
        /// </summary>
        public string ArchiveFileName => string.IsNullOrEmpty(ArchivePath) ? string.Empty : Path.GetFileName(ArchivePath);

        partial void OnArchivePathChanged(string? value) => OnPropertyChanged(nameof(ArchiveFileName));

        /// <summary>
        /// 是否正在安装插件
        /// </summary>
        [ObservableProperty]
        public partial bool IsInstallingPlugin { get; set; }

        /// <summary>
        /// 插件安装状态文本
        /// </summary>
        [ObservableProperty]
        public partial string PluginInstallStatus { get; set; } = string.Empty;

        public QuickAccessViewModel()
        {
            LoadEngineList();

        }

        /// <summary>
        /// 接收拖拽的文件路径，识别其中的压缩包
        /// </summary>
        [RelayCommand]
        public async Task AcceptArchive(IEnumerable<string>? paths)
        {
            var archive = paths?.FirstOrDefault(p => File.Exists(p) && ArchiveExtensions.Contains(Path.GetExtension(p)));

            if (archive is null)
            {
                await ModernDialog.ShowErrorAsync("请拖拽 .7z、.zip、.rar 等压缩包文件", "未识别到压缩包");
                return;
            }

            ArchivePath = archive;
        }

        /// <summary>
        /// 拖入插件压缩包，自动解压并安装到对应版本的引擎
        /// </summary>
        [RelayCommand]
        public async Task InstallPlugin(IEnumerable<string>? paths)
        {
            if (IsInstallingPlugin)
            {
                return;
            }

            var archive = paths?.FirstOrDefault(p => File.Exists(p) && ArchiveExtensions.Contains(Path.GetExtension(p)));
            if (archive is null)
            {
                await ModernDialog.ShowErrorAsync("请拖拽 .7z、.zip、.rar 等插件压缩包文件", "未识别到压缩包");
                return;
            }

            ArchivePath = archive;
            IsInstallingPlugin = true;
            PluginInstallStatus = $"正在安装 {Path.GetFileName(archive)} ...";

            try
            {
                var result = await PluginInstaller.InstallAsync(archive, LoadEngines());
                PluginInstallStatus = result.Message;

                if (result.Success)
                {
                    SoundFX.PlaySound(0);
                    await ModernDialog.ShowInfoAsync($"{result.Message}\n{result.DestinationPath}", "插件安装成功");
                }
                else
                {
                    await ModernDialog.ShowErrorAsync(result.Message, result.VersionMismatch ? "版本不对应" : "安装失败");
                }
            }
            finally
            {
                IsInstallingPlugin = false;
            }
        }

        /// <summary>
        /// 获取已配置的引擎列表，并自动识别 Epic 启动器中已安装的引擎路径
        /// </summary>
        private static List<EngineInfo> LoadEngines()
        {
            List<EngineInfo> engines = [];

            // settings.json 中手动配置的引擎
            if (File.Exists(AppPaths.SettingsFilePath))
            {
                try
                {
                    var settings = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(AppPaths.SettingsFilePath));
                    engines.AddRange(settings?.Engines ?? []);
                }
                catch
                {
                    // settings.json 损坏时忽略，继续尝试自动识别
                }
            }

            // 从 Epic 启动器的 LauncherInstalled.dat 自动识别引擎路径
            try
            {
                var launcherDataPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Epic", "UnrealEngineLauncher", "LauncherInstalled.dat");

                if (File.Exists(launcherDataPath))
                {
                    var data = JsonSerializer.Deserialize<LauncherInstalledData>(File.ReadAllText(launcherDataPath));
                    foreach (var entry in data?.InstallationList ?? [])
                    {
                        if (entry.ArtifactId?.StartsWith("UE_") == true
                            && !string.IsNullOrEmpty(entry.InstallLocation)
                            && !engines.Any(e => string.Equals(e.Path, entry.InstallLocation, StringComparison.OrdinalIgnoreCase)))
                        {
                            engines.Add(new EngineInfo
                            {
                                Path = entry.InstallLocation,
                                Version = entry.ArtifactId["UE_".Length..]
                            });
                        }
                    }
                }
            }
            catch
            {
                // 自动识别失败时仅使用 settings.json 中的引擎
            }

            return engines;
        }

        [RelayCommand]
        private static void OpenPluginDirectory(object selectedEngine)
        {
            if (selectedEngine != null)
            {
                dynamic engine = selectedEngine;
                string pluginPath = Path.Combine(engine.Path, "Engine", "Plugins", "Marketplace");

                if (Directory.Exists(pluginPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = pluginPath,
                        UseShellExecute = true
                    });
                }
                else
                {
                    Directory.CreateDirectory(pluginPath);   
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = pluginPath,
                        UseShellExecute = true
                    });
                    // _ = ModernDialog.ShowErrorAsync("目录不存在", $"未找到插件目录：\n{pluginPath}");
                 
                }
            }
        }

        [RelayCommand]
        private static void OpenCustomDirectory(object selectedCustomButton)
        {

            dynamic customButton = selectedCustomButton;
            string path = customButton.Path;

            if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true
                });
            }
            else
            {
                _ = ModernDialog.ShowErrorAsync("目录不存在", $"未找到目录：\n{path}");
            }

        }

        [RelayCommand]
        private static void OpenWebsite(string url)
        {
            if (!string.IsNullOrEmpty(url))
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
        }

        [RelayCommand]
        private async Task AddCustom()
        {
            var button = await ModernDialog.ShowAddCustomDialogAsync();
            if (button == null)
            {
                return;
            }

            try
            {
                var settings = SettingsStore.Load();
                settings.CustomButtons ??= [];
                settings.CustomButtons.Add(button);
                SettingsStore.Save(settings);
                LoadCustomButtons();
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"保存自定义按钮失败：{ex.Message}", "错误");
            }
        }

        [RelayCommand]
        private async Task DeleteCustom()
        {
            if (await ModernDialog.ShowDeleteCustomDialogAsync())
            {
                LoadCustomButtons();
            }
        }

        private void LoadEngineList()
        {
            try
            {
                if (!File.Exists(AppPaths.SettingsFilePath))
                {
                    return;
                }

                var json = File.ReadAllText(AppPaths.SettingsFilePath);
                var settings = JsonSerializer.Deserialize<SettingsData>(json);
                var engineList = settings?.Engines ?? [];
                Engines = new ObservableCollection<object>(engineList.Select(e => new { DisplayName = $"UE {e.Version}", e.Path }));

                var customButtonList = settings?.CustomButtons ?? [];
                CustomButtons = new ObservableCollection<object>(customButtonList.Select(cb => new { DisplayName = cb.Name, cb.Path }));
            }
            catch
            {
              
                Engines = [];
                CustomButtons = [];
                _ = ModernDialog.ShowInfoAsync("settings.json 文件已损坏，已重置为默认状态", "提示");
            }
        }

        public void LoadCustomButtons()
        {
            try
            {
                if (!File.Exists(AppPaths.SettingsFilePath))
                {
                    return;
                }

                var json = File.ReadAllText(AppPaths.SettingsFilePath);
                var settings = JsonSerializer.Deserialize<SettingsData>(json);
                var customButtonList = settings?.CustomButtons ?? [];
                CustomButtons = new ObservableCollection<object>(customButtonList.Select(cb => new { DisplayName = cb.Name, cb.Path }));
            }
            catch
            {
                CustomButtons = [];
                _ = ModernDialog.ShowInfoAsync("settings.json 文件已损坏，已重置为默认状态", "提示");
            }
        }


    }
}