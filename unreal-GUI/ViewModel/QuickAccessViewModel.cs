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
        private static async Task AddCustom()
        {
            await ModernDialog.ShowAddCustomDialogAsync(ModernDialog.GetOptions());
        }

        [RelayCommand]
        private static async Task DeleteCustom()
        {
            await ModernDialog.ShowDeleteCustomDialogAsync();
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