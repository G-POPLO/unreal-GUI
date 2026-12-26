using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Toolkit.Uwp.Notifications;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using System.Windows.Media.Imaging;
using unreal_GUI.Model;
using unreal_GUI.Model.Basic;
using unreal_GUI.Model.Features;
using Windows.UI.Notifications;


namespace unreal_GUI.ViewModel
{
    public partial class TemplatesViewModel : ObservableObject
    {
        // FeatureCore实例，用于创建功能包
        private readonly FeatureCore _featureCore = new();

        [ObservableProperty]
        public partial string ProjectPath { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string TemplateName { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string TemplateDescriptionEn { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string TemplateDescriptionZhHans { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string TemplateDescriptionJa { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string TemplateDescriptionKo { get; set; } = string.Empty;

        // 动态类别集合
        [ObservableProperty]
        public partial ObservableCollection<CategoryViewModel> TemplateCategories { get; set; } = [];

        [ObservableProperty]
        public partial CategoryViewModel SelectedCategory { get; set; } = null!;

        partial void OnSelectedCategoryChanged(CategoryViewModel? oldValue, CategoryViewModel? newValue)
        {
            // 当选中类别变化时，更新IsSelected属性
            if (oldValue != null)
            {
                oldValue.IsSelected = false;
            }
            if (newValue != null)
            {
                newValue.IsSelected = true;
            }
        }



        // 选择类别的命令
        [RelayCommand]
        private void SelectCategory(CategoryViewModel category)
        {
            SelectedCategory = category;
        }

        // 类别视图模型类
        public partial class CategoryViewModel : ObservableObject
        {
            [ObservableProperty]
            public partial string Key { get; set; } = string.Empty;

            [ObservableProperty]
            public partial string DisplayName { get; set; } = string.Empty;

            [ObservableProperty]
            public partial string Description { get; set; } = string.Empty;

            [ObservableProperty]
            public partial bool IsMajorCategory { get; set; }

            [ObservableProperty]
            public partial bool IsSelected { get; set; }
        }

        // 模板图标和预览图
        [ObservableProperty]
        public partial BitmapImage TemplateIcon { get; set; } = null!;

        [ObservableProperty]
        public partial BitmapImage TemplatePreview { get; set; } = null!;

        // 图片文件路径（用于后续复制操作）
        [ObservableProperty]
        public partial string TemplateIconPath { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string TemplatePreviewPath { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string PictureTipText { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string PictureTipLText { get; set; } = string.Empty;

        // 可用引擎列表
        [ObservableProperty]
        public partial ObservableCollection<EngineDisplayInfo> AvailableEngines { get; set; } = null!;

        [ObservableProperty]
        public partial EngineDisplayInfo SelectedEngine { get; set; } = null!;

        partial void OnSelectedEngineChanged(EngineDisplayInfo? oldValue, EngineDisplayInfo? newValue)
        {
            // 当引擎选择变化时，加载对应的类别
            if (newValue != null)
            {
                // 使用安全 fire-and-forget 包装，避免异常被静默吞没
                _ = LoadCategoriesSafelyAsync();
            }
        }

        // 安全加载类别，捕获所有异常（含 ShowErrorAsync 自身异常）
        private async Task LoadCategoriesSafelyAsync()
        {
            try
            {
                await LoadCategoriesAsync();
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"加载类别失败: {ex.Message}", "错误");
            }
        }



        // 1. 添加Id属性用于绑定
        [ObservableProperty]
        public partial string ProjectId { get; set; } = string.Empty;

        // 控制是否允许项目创建
        [ObservableProperty]
        public partial bool IsProjectSelected { get; set; } = true;

        [ObservableProperty]
        public partial bool EnableMultiLanguageConfig { get; set; }

        // 注意：EngineInfo类已在JsonConfig.cs中定义，这里使用自定义的显示包装类
        public partial class EngineDisplayInfo : ObservableObject
        {
            [ObservableProperty]
            public partial string DisplayName { get; set; } = string.Empty;

            [ObservableProperty]
            public partial string Path { get; set; } = string.Empty;
        }


        // 浏览图标命令
        [RelayCommand]
        private async Task BrowseIconAsync()
        {
            var openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "PNG图片文件 (*.png)|*.png|所有文件 (*.*)|*.*";
            openFileDialog.Title = "选择模板图标";
            openFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    // 验证图片尺寸
                    using var img = System.Drawing.Image.FromFile(openFileDialog.FileName);
                    if (img.Width >= 128 && img.Height >= 128)
                    {
                        // 保存图片路径（用于后续复制到Media文件夹）
                        TemplateIconPath = openFileDialog.FileName;

                        // 更新UI显示
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.UriSource = new Uri(openFileDialog.FileName, UriKind.Absolute);
                        bitmap.EndInit();
                        TemplateIcon = bitmap;
                    }
                    else
                    {
                        await ModernDialog.ShowInfoAsync("图标尺寸太小，推荐使用128x128像素或更大的图片。", "提示");
                    }
                }
                catch (Exception ex)
                {
                    await ModernDialog.ShowInfoAsync($"选择图标失败: {ex.Message}", "提示");
                }
            }
        }

        // 浏览预览图命令
        [RelayCommand]
        private async Task BrowsePreviewAsync()
        {
            var openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "PNG图片文件 (*.png)|*.png|所有文件 (*.*)|*.*";
            openFileDialog.Title = "选择模板预览图";
            openFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    // 验证图片尺寸
                    using var img = System.Drawing.Image.FromFile(openFileDialog.FileName);
                    if (img.Width >= 400 && img.Height >= 200)
                    {
                        // 保存图片路径（用于后续复制到Media文件夹）
                        TemplatePreviewPath = openFileDialog.FileName;

                        // 更新UI显示
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.UriSource = new Uri(openFileDialog.FileName, UriKind.Absolute);
                        bitmap.EndInit();
                        TemplatePreview = bitmap;

                        // 更新提示文本
                        PictureTipText = "已选择模板预览图。";
                        PictureTipLText = Path.GetFileName(openFileDialog.FileName);
                    }
                    else
                    {
                        await ModernDialog.ShowInfoAsync("预览图尺寸太小，推荐使用400x200像素或更大的图片。", "提示");
                    }
                }
                catch (Exception ex)
                {
                    await ModernDialog.ShowInfoAsync($"选择预览图失败: {ex.Message}", "提示");
                }
            }
        }

        // 创建模板或功能包命令
        [RelayCommand]
        private async Task CreateTemplateAsync()
        {
            // 验证必要信息
            if (string.IsNullOrEmpty(ProjectPath))
            {
                await ModernDialog.ShowInfoAsync("请选择项目文件夹。", "提示");
                return;
            }

            if (string.IsNullOrEmpty(TemplateName))
            {
                await ModernDialog.ShowInfoAsync("请输入模板名称。", "提示");
                return;
            }

            if (string.IsNullOrEmpty(TemplateDescriptionEn))
            {
                await ModernDialog.ShowInfoAsync("请输入英文描述（必填）。", "提示");
                return;
            }

            if (SelectedEngine == null)
            {
                await ModernDialog.ShowInfoAsync("请选择引擎版本。", "提示");
                return;
            }

            try
            {
                // 根据IsProjectSelected的值决定创建模板还是功能包
                if (IsProjectSelected)
                {
                    // 创建模板项目
                    // 创建TemplateDefs.ini文件
                    if (!await CreateTemplateDefsIniAsync())
                    {
                        return;
                    }

                    // 创建Media文件夹并复制图片（项目复制之前）
                    await CreateMediaFolderAndCopyImagesAsync();

                    // 复制项目到引擎Templates目录
                    if (!await CopyProjectToTemplatesAsync())
                    {
                        return;
                    }

                    await ModernDialog.ShowInfoAsync($"模板 '{TemplateName}' 创建成功！", "成功");
                }
                else
                {
                    // 创建功能包
                    // 检查UnrealPak是否可用
                    if (!FeatureCore.IsUnrealPakAvailable(SelectedEngine.Path))
                    {
                        await ModernDialog.ShowErrorAsync("UnrealPak.exe不存在，请检查引擎路径是否正确。", "错误");
                        return;
                    }

                    // 使用英文描述作为功能包描述
                    string description = TemplateDescriptionEn;
                    // 使用模板名称作为搜索标签（暂时这样处理，后续可以根据需要扩展为多个标签）
                    string searchTags = TemplateName;

                    // 订阅资产复制进度事件
                    _featureCore.AssetCopyProgressReported += OnAssetCopyProgressReported;

                    try
                    {
                        // 生成功能包
                        bool success = await _featureCore.GenerateContentPackAsync(
                            SelectedEngine.Path,
                            TemplateName,
                            description,
                            searchTags,
                            ProjectPath,
                            true); // 自动安装到引擎目录

                        if (success)
                        {
                            SoundFX.PlaySound(4);
                            await ModernDialog.ShowInfoAsync($"功能包 '{TemplateName}' 创建成功！", "成功");
                        }
                        else
                        {
                            SoundFX.PlaySound(2);
                            await ModernDialog.ShowErrorAsync($"创建功能包失败。", "错误");
                        }
                    }
                    finally
                    {
                        // 取消订阅资产复制进度事件
                        _featureCore.AssetCopyProgressReported -= OnAssetCopyProgressReported;
                    }
                }
            }
            catch (Exception ex)
            {
                SoundFX.PlaySound(2);
                string operationName = IsProjectSelected ? "模板" : "功能包";
                await ModernDialog.ShowErrorAsync($"创建{operationName}失败: {ex.Message}", "错误");
            }
        }

        // 创建新类别命令
        [RelayCommand]
        private async Task AddCategoryAsync()
        {
            try
            {
                // 检查是否已选择引擎
                if (SelectedEngine == null)
                {
                    await ModernDialog.ShowInfoAsync("请先选择Unreal Engine版本。", "提示");
                    return;
                }

                // 获取TemplateCategories.ini文件路径
                string templateCategoriesPath = this.GetTemplateCategoriesPath();
                if (string.IsNullOrEmpty(templateCategoriesPath))
                {
                    await ModernDialog.ShowInfoAsync("无法获取模板类别配置文件路径。", "提示");
                    return;
                }

                // 确保模板目录存在
                string templateDir = Path.GetDirectoryName(templateCategoriesPath);
                Directory.CreateDirectory(templateDir);
                // 备份TemplateCategories.ini文件
                await BackupTemplateCategoriesAsync();
                // 显示添加类别对话框
                string enginePath = SelectedEngine.Path;
                var dialogResult = await ModernDialog.ShowCategoriesDialogAsync();
                if (dialogResult != null)
                {
                    await SaveCategoriesAsync(enginePath, dialogResult);
                }

            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"添加类别失败: {ex.Message}", "错误");
            }


        }

        /// <summary>
        /// 将对话框填写的类别写入 TemplateCategories.ini 并复制图标
        /// </summary>
        private static async Task SaveCategoriesAsync(string enginePath, CategoriesDialogResult data)
        {
            string templatesDir = Path.Combine(enginePath, "Templates");
            string categoriesFilePath = Path.Combine(templatesDir, "TemplateCategories.ini");

            try
            {
                Directory.CreateDirectory(templatesDir);
                AppendTextToFile(categoriesFilePath, data.CategoriesText);
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync("保存类别失败：" + ex.Message, "错误");
                return;
            }

            if (!string.IsNullOrEmpty(data.IconPath))
            {
                try
                {
                    string mediaDir = Path.Combine(templatesDir, "Media");
                    Directory.CreateDirectory(mediaDir);
                    File.Copy(data.IconPath, Path.Combine(mediaDir, data.CategoryKey + "_2X.png"), true);
                }
                catch (Exception ex)
                {
                    await ModernDialog.ShowErrorAsync("类别已保存，但复制图标失败：" + ex.Message, "错误");
                    return;
                }
            }

            await ModernDialog.ShowInfoAsync("类别已成功添加到TemplateCategories.ini文件。", "成功");
        }

        /// <summary>
        /// 将文本追加到指定文件
        /// </summary>
        private static void AppendTextToFile(string filePath, string text)
        {
            using var writer = new StreamWriter(filePath, true);
            // 文件已有内容时添加空行分隔不同类别
            if (writer.BaseStream.Length > 0)
            {
                writer.WriteLine();
            }
            writer.WriteLine(text);
        }

        // 重置命令
        [RelayCommand]
        private async Task RecoveryAsync()
        {
            try
            {
                var targetPath = GetTemplateCategoriesPath();
                if (string.IsNullOrEmpty(targetPath))
                {
                    await ModernDialog.ShowInfoAsync("无法获取目标配置文件路径。", "提示");
                    return;
                }

                var backupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backup");

                if (TryFindBackupToRestore(backupDir, out string backupPath, out string backupDescription))
                {
                    await RestoreFromBackupAsync(backupPath, backupDescription, targetPath);
                }
                else
                {
                    SoundFX.PlaySound(3);
                    await ModernDialog.ShowInfoAsync("未找到任何备份文件，无法恢复配置文件。", "提示");
                }
            }
            catch (Exception ex)
            {
                SoundFX.PlaySound(2);
                await ModernDialog.ShowErrorAsync($"恢复配置文件失败: {ex.Message}", "错误");
            }

            if (AvailableEngines.Count > 0)
            {
                SelectedEngine = AvailableEngines[0];
            }
        }

        // 查找要使用的备份文件：优先固定名称的原始备份，否则按时间倒序取最近的时间戳备份
        private static bool TryFindBackupToRestore(string backupDir, out string backupPath, out string description)
        {
            // 优先选择固定名称的原始备份
            var originalBackupPath = Path.Combine(backupDir, "TemplateCategories_Backup.ini");
            if (File.Exists(originalBackupPath))
            {
                backupPath = originalBackupPath;
                description = "原始备份文件";
                return true;
            }

            // 否则按时间倒序查找最近的时间戳备份
            var latestBackup = Directory.GetFiles(backupDir, "TemplateCategories_*.ini")
                .OrderByDescending(f => new FileInfo(f).LastWriteTime)
                .FirstOrDefault();

            if (latestBackup != null)
            {
                backupPath = latestBackup;
                description = $"最近备份 ({new FileInfo(latestBackup).LastWriteTime:yyyy-MM-dd HH:mm:ss})";
                return true;
            }

            backupPath = string.Empty;
            description = string.Empty;
            return false;
        }

        // 将指定备份恢复到目标路径
        private static async Task RestoreFromBackupAsync(string backupPath, string description, string targetPath)
        {
            File.Copy(backupPath, targetPath, true);
            SoundFX.PlaySound(4);
            await ModernDialog.ShowInfoAsync($"已从{description}恢复模板配置文件。", "成功");
        }

        // 重置表单字段
        [RelayCommand]
        private async Task ResetAsync()
        {
            try
            {
                // 清空所有输入字段
                ProjectPath = string.Empty;
                TemplateName = string.Empty;
                TemplateDescriptionEn = string.Empty;
                TemplateDescriptionZhHans = string.Empty;
                TemplateDescriptionJa = string.Empty;
                TemplateDescriptionKo = string.Empty;
                ProjectId = string.Empty;
                TemplateIconPath = string.Empty;
                TemplatePreviewPath = string.Empty;
                PictureTipText = string.Empty;
                PictureTipLText = string.Empty;

                // 清空图片显示
                TemplateIcon = null;
                TemplatePreview = null;

                // 重置选项
                IsProjectSelected = true;
                EnableMultiLanguageConfig = false;

                // 只有在选择了引擎时才重新加载类别
                if (SelectedEngine != null)
                {
                    await LoadCategoriesAsync();
                }

                SoundFX.PlaySound(4);
                await ModernDialog.ShowInfoAsync("表单已重置。", "成功");
            }
            catch (Exception ex)
            {
                SoundFX.PlaySound(2);
                await ModernDialog.ShowErrorAsync($"重置表单失败: {ex.Message}", "错误");
            }
        }

        // 打开备份文件夹命令
        [RelayCommand]
        private static async Task OpenBackupAsync()
        {
            try
            {
                string backupFolderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backup");

                // 如果备份文件夹不存在，创建它
                if (!Directory.Exists(backupFolderPath))
                {
                    Directory.CreateDirectory(backupFolderPath);
                    await ModernDialog.ShowInfoAsync("备份文件夹不存在，已创建新的备份文件夹。", "信息");
                }
                Process.Start(new ProcessStartInfo
                {
                    FileName = backupFolderPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"打开备份文件夹失败: {ex.Message}", "错误");
            }
        }


        // 构造函数
        public TemplatesViewModel()
        {
            AvailableEngines = [];
            TemplateCategories = [];
            // 启动时延迟加载引擎列表；异常仅记录到 Debug，不在启动阶段弹窗打扰用户
            _ = LoadEnginesSafelyAsync();
        }

        // 安全初始化引擎列表（fire-and-forget）
        private async Task LoadEnginesSafelyAsync()
        {
            try
            {
                await InitializeEngineListAsync();
            }
            catch (Exception ex)
            {
                // 仅记录异常，避免在启动阶段弹出错误对话框
                Debug.WriteLine($"初始化引擎列表失败: {ex.Message}");
            }
        }

        // 初始化引擎列表 - 使用SettingsViewModel中的数据结构获取引擎信息
        private async Task InitializeEngineListAsync()
        {
            if (!File.Exists(AppPaths.SettingsFilePath))
            {
                return;
            }

            string jsonContent = await File.ReadAllTextAsync(AppPaths.SettingsFilePath);
            // 从jsonContent反序列化设置数据
            var settings = JsonSerializer.Deserialize<SettingsData>(jsonContent);

            if (settings != null && settings.Engines != null)
            {
                foreach (var engine in settings.Engines.Where(e => e != null))
                {
                    AvailableEngines.Add(new()
                    {
                        DisplayName = $"Unreal Engine {engine.Version}",
                        Path = engine.Path
                    });
                }
            }
        }

        [RelayCommand]
        private async Task BrowseProjectAsync()
        {
            OpenFileDialog openFileDialog = new();
            openFileDialog.Filter = "Unreal Engine项目文件 (*.uproject)|*.uproject|所有文件 (*.*)|*.*";
            openFileDialog.Title = "选择Unreal Engine项目文件";
            openFileDialog.Multiselect = false;

            if (openFileDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(openFileDialog.FileName))
            {

                string projectFilePath = openFileDialog.FileName;
                // 获取项目文件夹路径（.uproject文件所在的目录）
                ProjectPath = Path.GetDirectoryName(projectFilePath);
                string projectName = Path.GetFileNameWithoutExtension(projectFilePath);

                ProjectId = await ReadProjectIdAsync(ProjectPath); // 绑定ID

                // 如果没有手动选择图标，尝试使用默认图标
                if (TemplateIcon == null)
                {
                    LoadDefaultProjectIcon();
                }
            }
            else
            {
                await ModernDialog.ShowInfoAsync("请选择有效的Unreal Engine项目文件（.uproject）", "提示");
            }
        }

        // 获取模板路径
        private string GetTemplateCategoriesPath()
        {
            return SelectedEngine == null ? string.Empty : Path.Combine(SelectedEngine.Path, "Templates", "TemplateCategories.ini");
        }

        // 加载并解析类别
        private async Task LoadCategoriesAsync()
        {
            try
            {
                // 先清除当前类别集合
                TemplateCategories.Clear();
                SelectedCategory = null;

                // 获取类别文件路径
                string categoriesPath = GetTemplateCategoriesPath();

                // 读取文件内容
                if (!File.Exists(categoriesPath))
                {
                    // 如果文件不存在，创建默认类别
                    await Task.Run(() => AddDefaultCategories());
                    return;
                }

                // 解析类别
                var categories = await Task.Run(() => CategoriesParser.ParseCategories(categoriesPath));

                // 转换为视图模型
                foreach (var category in categories)
                {
                    // 获取当前语言的显示名称（优先使用简体中文）
                    string displayName = category.LocalizedDisplayNames.FirstOrDefault(ldn =>
                        ldn.Language.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase))?.Text ??
                        category.LocalizedDisplayNames.FirstOrDefault()?.Text ?? category.Key;

                    // 获取当前语言的描述（优先使用简体中文）
                    string description = category.LocalizedDescriptions.FirstOrDefault(ldn =>
                        ldn.Language.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase))?.Text ??
                        category.LocalizedDescriptions.FirstOrDefault()?.Text ?? string.Empty;

                    TemplateCategories.Add(new CategoryViewModel
                    {
                        Key = category.Key,
                        DisplayName = displayName,
                        Description = description,
                        IsMajorCategory = category.IsMajorCategory,
                        IsSelected = false
                    });
                }

                // 默认选择第一个类别
                if (TemplateCategories.Count > 0)
                {
                    SelectedCategory = TemplateCategories[0];
                }
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"加载类别失败: {ex.Message}", "错误");
                // 出错时添加默认类别
                AddDefaultCategories();
            }
        }

        // 添加默认类别
        private void AddDefaultCategories()
        {
            // 添加默认的五个类别
            List<CategoryViewModel> categories = [
                new() {
                    Key = "Games",
                    DisplayName = "游戏 (Games)",
                    Description = "游戏开发相关模板",
                    IsMajorCategory = true,
                    IsSelected = false
                },
                new() {
                    Key = "ME",
                    DisplayName = "电影、电视和现场活动 (ME)",
                    Description = "媒体娱乐相关模板",
                    IsMajorCategory = true,
                    IsSelected = false
                },
                new() {
                    Key = "AEC",
                    DisplayName = "建筑、工程和建造 (AEC)",
                    Description = "建筑设计相关模板",
                    IsMajorCategory = true,
                    IsSelected = false
                },
                new() {
                    Key = "MFG",
                    DisplayName = "汽车、产品设计和生产 (MFG)",
                    Description = "制造设计相关模板",
                    IsMajorCategory = true,
                    IsSelected = false
                },
                new() {
                    Key = "SIM",
                    DisplayName = "模拟、室外地理、AR/VR项目 (SIM)",
                    Description = "模拟和虚拟现实相关模板",
                    IsMajorCategory = true,
                    IsSelected = false
                }
            ];

            foreach (var category in categories)
            {
                TemplateCategories.Add(category);
            }

            // 默认选择第一个类别
            if (TemplateCategories.Count > 0)
            {
                SelectedCategory = TemplateCategories[0];
            }
        }


        // 读取项目ID
        private static async Task<string> ReadProjectIdAsync(string projectPath)
        {
            try
            {
                var configPath = Path.Combine(projectPath, "Config", "DefaultGame.ini");
                if (File.Exists(configPath))
                {
                    foreach (var line in await File.ReadAllLinesAsync(configPath))
                    {
                        if (line.Trim().StartsWith("ProjectID=", StringComparison.OrdinalIgnoreCase))
                        {
                            return line.Split('=', 2)[1].Trim('"').Trim();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowInfoAsync($"读取项目ID失败: {ex.Message}", "提示");
            }
            return string.Empty;
        }

        // 加载默认项目图标（同步方法，内部无 IO 等待）
        private void LoadDefaultProjectIcon()
        {
            try
            {
                if (string.IsNullOrEmpty(ProjectPath))
                    return;

                // 检查Saved\AutoScreenshot.png是否存在
                string defaultIconPath = Path.Combine(ProjectPath, "Saved", "AutoScreenshot.png");

                if (!File.Exists(defaultIconPath))
                    return;

                // 验证图片尺寸
                using var img = System.Drawing.Image.FromFile(defaultIconPath);
                if (img.Width >= 64 && img.Height >= 64) // 最小尺寸要求
                {
                    TemplateIconPath = defaultIconPath;

                    // 更新UI显示
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad; // 立即加载并释放文件句柄
                    bitmap.UriSource = new Uri(defaultIconPath, UriKind.Absolute);
                    bitmap.EndInit();
                    TemplateIcon = bitmap;
                }
            }
            catch (Exception ex)
            {
                // 静默失败，不影响用户操作
                Debug.WriteLine($"加载默认图标失败: {ex.Message}");
            }
        }

        // 备份TemplateCategories.ini文件
        private async Task<bool> BackupTemplateCategoriesAsync()
        {
            try
            {
                var sourcePath = GetTemplateCategoriesPath();
                if (!File.Exists(sourcePath))
                {
                    await ModernDialog.ShowInfoAsync("找不到TemplateCategories.ini文件。", "提示");
                    return false;
                }

                // 创建Backup文件夹
                var backupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backup");
                Directory.CreateDirectory(backupDir);

                // 备份文件，添加时间戳
                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var backupPath = Path.Combine(backupDir, $"TemplateCategories_{timestamp}.ini");
                File.Copy(sourcePath, backupPath, true);

                //同时创建一个没有时间戳的备份，用于重置功能
                var resetBackupPath = Path.Combine(backupDir, "TemplateCategories_Backup.ini");
                File.Copy(sourcePath, resetBackupPath, true);

                return true;
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"备份文件失败: {ex.Message}", "错误");
                return false;
            }
        }

        // 写入TemplateDefs.ini文件
        private async Task<bool> CreateTemplateDefsIniAsync()
        {
            try
            {
                if (string.IsNullOrEmpty(ProjectPath) || string.IsNullOrEmpty(TemplateName) || string.IsNullOrEmpty(TemplateDescriptionEn))
                {
                    return false;
                }

                // 获取选中的类别
                string category = SelectedCategory?.Key; // 默认类别

                // 写入TemplateDefs.ini的内容（使用 StringBuilder 避免 O(n²) 字符串复制）
                var sb = new StringBuilder();
                sb.Append("[/Script/GameProjectGeneration.TemplateProjectDefs]\n\n");
                sb.Append($"Categories={category}\n");
                sb.Append($"ProjectID={ProjectId}\n");
                sb.Append($"bAllowProjectCreation={(IsProjectSelected ? "true" : "false")}\n");
                sb.Append($"LocalizedDisplayNames=(Language=\"en\", Text=\"{TemplateName}\")\n");
                sb.Append($"LocalizedDescriptions=(Language=\"en\", Text=\"{TemplateDescriptionEn}\")\n");

                // 添加其他语言描述（如果提供）
                if (!string.IsNullOrEmpty(TemplateDescriptionZhHans))
                {
                    sb.Append($"LocalizedDisplayNames=(Language=\"zh-Hans\", Text=\"{TemplateName}\")\n");
                    sb.Append($"LocalizedDescriptions=(Language=\"zh-Hans\", Text=\"{TemplateDescriptionZhHans}\")\n");
                }

                if (!string.IsNullOrEmpty(TemplateDescriptionJa))
                {
                    sb.Append($"LocalizedDisplayNames=(Language=\"ja\", Text=\"{TemplateName}\")\n");
                    sb.Append($"LocalizedDescriptions=(Language=\"ja\", Text=\"{TemplateDescriptionJa}\")\n");
                }

                if (!string.IsNullOrEmpty(TemplateDescriptionKo))
                {
                    sb.Append($"LocalizedDisplayNames=(Language=\"ko\", Text=\"{TemplateName}\")\n");
                    sb.Append($"LocalizedDescriptions=(Language=\"ko\", Text=\"{TemplateDescriptionKo}\")\n");
                }

                // 添加忽略的文件夹和文件
                sb.Append("\nFoldersToIgnore=Media\n");
                sb.Append("FilesToIgnore=\"Config/TemplateDefs.ini\"\n");
                sb.Append("\n; Ignore template-specific files\n");
                sb.Append("FilesToIgnore=\"%TEMPLATENAME%.uproject\"\n");
                sb.Append("FilesToIgnore=\"%TEMPLATENAME%.png\"\n");
                sb.Append("FilesToIgnore=\"Config/TemplateDefs.ini\"\n");
                sb.Append("FilesToIgnore=\"Manifest.json\"\n");
                sb.Append("\n; Rename the source code directory\n");
                sb.Append("FolderRenames=(From=\"Source/%TEMPLATENAME%\", To=\"Source/%PROJECTNAME%\")\n");
                sb.Append("FolderRenames=(From=\"Source/%TEMPLATENAME%Editor\", To=\"Source/%PROJECTNAME%Editor\")\n");
                sb.Append("\n; Filename replacement rules (Case sensitivity of string matching when bCaseSensitive=true)\n");
                sb.Append("FilenameReplacements=(Extensions=(\"cpp\",\"h\",\"ini\",\"cs\"), From=\"%TEMPLATENAME_UPPERCASE%\", To=\"%PROJECTNAME_UPPERCASE%\", bCaseSensitive=true)\n");
                sb.Append("FilenameReplacements=(Extensions=(\"cpp\",\"h\",\"ini\",\"cs\"), From=\"%TEMPLATENAME_LOWERCASE%\", To=\"%PROJECTNAME_LOWERCASE%\", bCaseSensitive=true)\n");
                sb.Append("FilenameReplacements=(Extensions=(\"cpp\",\"h\",\"ini\",\"cs\"), From=\"%TEMPLATENAME%\", To=\"%PROJECTNAME%\", bCaseSensitive=false)\n");
                sb.Append("\n; File content replacement\n");
                sb.Append("ReplacementsInFiles=(Extensions=(\"cpp\",\"h\",\"ini\",\"cs\",\"uplugin\"), From=\"%TEMPLATENAME%\", To=\"%PROJECTNAME%\", bCaseSensitive=false)\n");
                sb.Append("ReplacementsInFiles=(Extensions=(\"cpp\",\"h\",\"ini\",\"cs\",\"uplugin\"), From=\"%TEMPLATENAME_UPPERCASE%\", To=\"%PROJECTNAME_UPPERCASE%\", bCaseSensitive=true)\n");
                sb.Append("ReplacementsInFiles=(Extensions=(\"cpp\",\"h\",\"ini\",\"cs\",\"uplugin\"), From=\"%TEMPLATENAME_LOWERCASE%\", To=\"%PROJECTNAME_LOWERCASE%\", bCaseSensitive=true)\n");

                string iniContent = sb.ToString();

                // 创建Config目录并写入文件
                string configDir = Path.Combine(ProjectPath, "Config");
                Directory.CreateDirectory(configDir);

                string templateDefsPath = Path.Combine(configDir, "TemplateDefs.ini");
                await File.WriteAllTextAsync(templateDefsPath, iniContent);

                return true;
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"写入TemplateDefs.ini失败: {ex.Message}", "错误");
                return false;
            }
        }

        // 复制项目到引擎Templates目录
        private async Task<bool> CopyProjectToTemplatesAsync()
        {
            try
            {
                var targetDir = Path.Combine(SelectedEngine.Path, "Templates", TemplateName);

                //如果目标目录已存在，删除它
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, true);
                }

                // 计算需要复制的文件总数（已排除无关目录/文件）
                var totalFiles = CountFilesToCopy(ProjectPath);

                // 如果文件较多（超过50个），显示进度通知
                if (totalFiles > 50)
                {
                    await CopyProjectWithProgressAsync(ProjectPath, targetDir, totalFiles);
                }
                else
                {
                    // 文件较少时直接复制
                    await CopyDirectoryAsync(ProjectPath, targetDir);
                }

                return true;
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowInfoAsync($"复制项目到Templates目录失败: {ex.Message}", "提示");
                return false;
            }
        }

        // 统计需要复制的文件总数（排除无关目录/文件）
        private static int CountFilesToCopy(string sourceDir)
        {
            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                return 0;
            }

            int count = 0;
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                if (!IsFileExcluded(Path.GetFileName(file)))
                {
                    count++;
                }
            }

            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                if (!IsDirectoryExcluded(Path.GetFileName(dir)))
                {
                    count += CountFilesToCopy(dir);
                }
            }

            return count;
        }


        // 带进度的目录复制方法
#pragma warning disable CA1822 // 将成员标记为 static
        private async Task CopyProjectWithProgressAsync(string sourceDir, string destinationDir, int totalFiles)
#pragma warning restore CA1822 // 将成员标记为 static
        {
            // Toast 通知初始化（带进度条）
            string toastTag = "copy-progress";
            string toastGroup = "copy-group";
            var toastContent = new ToastContentBuilder()
                .AddText($"正在复制项目文件")
                .AddText($"文件总数: {totalFiles}")
                .AddVisualChild(new AdaptiveProgressBar()
                {
                    Title = "复制进度",
                    Value = new BindableProgressBarValue("progressValue"),
                    ValueStringOverride = new BindableString("progressText"),
                    Status = new BindableString("currentFile")
                })
                .GetToastContent();

            // 创建通知并设置初始数据
            var toast = new ToastNotification(toastContent.GetXml())
            {
                Tag = toastTag,
                Group = toastGroup,
                Data = new NotificationData()
                {
                    Values =
                    {
                        ["progressValue"] = "0.00",
                        ["progressText"] = "0%",
                        ["currentFile"] = "准备中..."
                    },
                    SequenceNumber = 1
                }
            };

            ToastNotificationManagerCompat.CreateToastNotifier().Show(toast);

            // 在后台线程执行复制操作，避免阻塞UI线程
            await Task.Run(async () =>
            {
                var progressState = new ProgressState
                {
                    FilesCopied = 0,
                    SequenceNumber = 1,
                    TotalFiles = totalFiles,
                    ToastTag = toastTag,
                    ToastGroup = toastGroup
                };

                // 递归复制目录
                await CopyDirectoryAsync(sourceDir, destinationDir, progressState);

                // 复制完成后更新通知状态
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    var finalData = new NotificationData
                    {
                        SequenceNumber = progressState.SequenceNumber++
                    };
                    finalData.Values["progressValue"] = "1.00";
                    finalData.Values["progressText"] = "100%";
                    finalData.Values["currentFile"] = "复制完成！";
                    ToastNotificationManagerCompat.CreateToastNotifier().Update(finalData, toastTag, toastGroup);
                });

                // 稍后关闭通知
                await Task.Delay(2000);
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    ToastNotificationManagerCompat.History.Remove(toastTag, toastGroup);
                });
            });
        }

        // 进度状态类
        private class ProgressState
        {
            public int FilesCopied { get; set; }
            public uint SequenceNumber { get; set; }
            public int TotalFiles { get; set; }
            public string ToastTag { get; set; } = string.Empty;
            public string ToastGroup { get; set; } = string.Empty;
        }

        // 模板复制时需要排除的目录（IDE缓存、UE中间产物、构建输出等）
        private static readonly HashSet<string> ExcludedDirectories = new(StringComparer.OrdinalIgnoreCase)
        {
            ".vs", ".idea", ".vscode", ".vsconfig", ".git", ".svn",
            "Intermediate", "Binaries", "Saved", "DerivedDataCache",
            "Build", "obj", "bin"

        };

        // 模板复制时需要排除的文件
        private static readonly HashSet<string> ExcludedFiles = new(StringComparer.OrdinalIgnoreCase)
        {
            ".DS_Store", "Thumbs.db"
        };

        // 模板复制时需要排除的扩展名（仅保留现代VS/MSVC在项目根目录会生成的文件）
        private static readonly HashSet<string> ExcludedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".VC.db", ".VC.opendb"
        };

        // 判断目录是否应被排除
        private static bool IsDirectoryExcluded(string dirName)
        {
            return ExcludedDirectories.Contains(dirName);
        }

        // 判断文件是否应被排除
        private static bool IsFileExcluded(string fileName)
        {
            if (ExcludedFiles.Contains(fileName))
            {
                return true;
            }

            string ext = Path.GetExtension(fileName);
            return !string.IsNullOrEmpty(ext) && ExcludedExtensions.Contains(ext);
        }

        // 异步目录复制方法（支持进度报告）
        private static async Task CopyDirectoryAsync(string sourceDir, string destinationDir, ProgressState? progressState = null)
        {
            if (string.IsNullOrEmpty(sourceDir) || string.IsNullOrEmpty(destinationDir))
            {
                throw new ArgumentException("源目录和目标目录路径不能为空");
            }

            if (!Directory.Exists(sourceDir))
            {
                throw new DirectoryNotFoundException($"源目录不存在: {sourceDir}");
            }

            // 创建目标目录
            Directory.CreateDirectory(destinationDir);

            // 复制文件
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var fileName = Path.GetFileName(file);

                // 跳过被排除的文件
                if (IsFileExcluded(fileName))
                {
                    continue;
                }

                var destFile = Path.Combine(destinationDir, fileName);

                if (progressState != null)
                {
                    // 带进度的异步复制
                    using var sourceStream = File.OpenRead(file);
                    using var destStream = File.Create(destFile);
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await sourceStream.ReadAsync(buffer)) > 0)
                    {
                        await destStream.WriteAsync(buffer.AsMemory(0, read));
                    }

                    progressState.FilesCopied++;

                    // 更新进度（每复制10个文件或文件总数少于100时每个都更新）
                    if (progressState.FilesCopied % 10 == 0 || progressState.TotalFiles < 100)
                    {
                        double progress = progressState.FilesCopied / (double)progressState.TotalFiles;
                        int percent = (int)(progress * 100);

                        var data = new NotificationData
                        {
                            SequenceNumber = progressState.SequenceNumber++
                        };
                        data.Values["progressValue"] = progress.ToString("F2");
                        data.Values["progressText"] = $"{percent}%";
                        data.Values["currentFile"] = $"正在复制: {fileName}";

                        // 在UI线程上更新Toast通知
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            ToastNotificationManagerCompat.CreateToastNotifier().Update(data, progressState.ToastTag, progressState.ToastGroup);
                        });
                    }
                }
                else
                {
                    // 简单的异步复制（File.Copy 本身为同步 IO，避免无意义地占用 ThreadPool 线程）
                    File.Copy(file, destFile, true);
                }
            }

            // 递归复制子目录（跳过被排除的目录）
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                var dirName = Path.GetFileName(dir);

                // 跳过被排除的目录
                if (IsDirectoryExcluded(dirName))
                {
                    continue;
                }

                var destDir = Path.Combine(destinationDir, dirName);
                await CopyDirectoryAsync(dir, destDir, progressState);
            }
        }

        [RelayCommand]
        private async Task OpenTemplateAsync()
        {
            try
            {
                if (SelectedEngine == null)
                {
                    await ModernDialog.ShowInfoAsync("请先选择引擎版本。", "提示");
                    return;
                }

                string templateFolderPath = Path.Combine(SelectedEngine.Path, "Templates");

                // 如果模板文件夹不存在，显示提示
                if (!Directory.Exists(templateFolderPath))
                {
                    await ModernDialog.ShowInfoAsync("模板文件夹不存在。", "提示");
                    return;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = templateFolderPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"打开模板文件夹失败: {ex.Message}", "错误");
            }
        }

        // 复制图片到项目的Media文件夹
        private async Task CreateMediaFolderAndCopyImagesAsync()
        {
            try
            {
                if (string.IsNullOrEmpty(ProjectPath) || string.IsNullOrEmpty(TemplateName))
                {
                    return;
                }

                // 创建项目的Media目录
                var projectMediaDir = Path.Combine(ProjectPath, "Media");
                Directory.CreateDirectory(projectMediaDir);

                // 检查是否有手动选择的图标
                bool iconCopied = false;
                if (!string.IsNullOrEmpty(TemplateIconPath) && File.Exists(TemplateIconPath))
                {
                    var iconDestPath = Path.Combine(projectMediaDir, $"{TemplateName}.png");
                    File.Copy(TemplateIconPath, iconDestPath, true);
                    iconCopied = true;
                }

                // 如果没有手动选择图标，尝试使用Saved目录下的AutoScreenshot.png作为默认图标
                if (!iconCopied)
                {
                    var savedScreenshotPath = Path.Combine(ProjectPath, "Saved", "AutoScreenshot.png");
                    if (File.Exists(savedScreenshotPath))
                    {
                        var iconDestPath = Path.Combine(projectMediaDir, $"{TemplateName}.png");
                        File.Copy(savedScreenshotPath, iconDestPath, true);
                        //await ModernDialog.ShowInfoAsync($"已使用项目Saved目录中的AutoScreenshot.png作为默认图标", "信息");
                    }
                }

                // 复制预览图（如果有）
                if (!string.IsNullOrEmpty(TemplatePreviewPath) && File.Exists(TemplatePreviewPath))
                {
                    var previewDestPath = Path.Combine(projectMediaDir, $"{TemplateName}_Preview.png");
                    File.Copy(TemplatePreviewPath, previewDestPath, true);
                }
            }
            catch (Exception ex)
            {
                await ModernDialog.ShowErrorAsync($"创建Media文件夹并复制图片失败: {ex.Message}", "错误");
            }
        }

        // 处理资产复制进度事件
        private void OnAssetCopyProgressReported(object sender, AssetCopyProgressEventArgs e)
        {
            // Toast 通知初始化（带进度条）
            string toastTag = "asset-copy-progress";
            string toastGroup = "asset-copy-group";

            // 仅在主线程上执行UI更新；使用 Func<Task> 重载以支持 async lambda
            System.Windows.Application.Current.Dispatcher.Invoke(async () =>
            {
                // 如果是第一次显示进度，则显示初始通知
                if (e.FilesCopied == 1)
                {
                    var toastContent = new ToastContentBuilder()
                        .AddText($"正在复制内容包资产")
                        .AddText($"文件总数: {e.TotalFiles}")
                        .AddVisualChild(new AdaptiveProgressBar()
                        {
                            Title = "资产复制进度",
                            Value = new BindableProgressBarValue("progressValue"),
                            ValueStringOverride = new BindableString("progressText"),
                            Status = new BindableString("currentFile")
                        })
                        .GetToastContent();

                    // 创建通知并设置初始数据
                    var toast = new ToastNotification(toastContent.GetXml())
                    {
                        Tag = toastTag,
                        Group = toastGroup,
                        Data = new NotificationData()
                        {
                            Values =
                            {
                                ["progressValue"] = "0.00",
                                ["progressText"] = "0%",
                                ["currentFile"] = "准备中..."
                            },
                            SequenceNumber = 1
                        }
                    };

                    ToastNotificationManagerCompat.CreateToastNotifier().Show(toast);
                }

                // 更新进度
                double progress = e.FilesCopied / (double)e.TotalFiles;
                int percent = (int)(progress * 100);

                var data = new NotificationData
                {
                    SequenceNumber = (uint)e.FilesCopied  // 使用文件计数作为序列号
                };
                data.Values["progressValue"] = progress.ToString("F2");
                data.Values["progressText"] = $"{percent}%";
                data.Values["currentFile"] = $"正在复制: {e.CurrentFile}";

                ToastNotificationManagerCompat.CreateToastNotifier().Update(data, toastTag, toastGroup);

                // 如果复制完成，延迟移除通知（await 而非 fire-and-forget）
                if (e.FilesCopied == e.TotalFiles)
                {
                    await Task.Delay(2000);
                    ToastNotificationManagerCompat.History.Remove(toastTag, toastGroup);
                }
            });
        }
    }
}