using System.Windows;
using unreal_GUI.Model.Basic;
using unreal_GUI.ViewModel;

namespace unreal_GUI
{
    /// <summary>
    /// QuickAccess.xaml 的交互逻辑
    /// </summary>
    public partial class QuickAccess : System.Windows.Controls.UserControl
    {
        private readonly QuickAccessViewModel viewModel;

        public QuickAccess()
        {
            InitializeComponent();
            viewModel = new QuickAccessViewModel();
            DataContext = viewModel;

            // 插件压缩包拖拽自动安装
            PluginInstallDropZone.DragOver += PluginInstallDropZone_DragOver;
            PluginInstallDropZone.Drop += PluginInstallDropZone_Drop;

            // 订阅ModernDialog的导航请求事件以刷新自定义按钮
            ModernDialog.NavigationRequested += OnNavigationRequested;
        }

        private static void ArchiveDropZone_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void ArchiveDropZone_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            {
                _ = viewModel.AcceptArchive(paths);
            }

            e.Handled = true;
        }

        private static void PluginInstallDropZone_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void PluginInstallDropZone_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            {
                _ = viewModel.InstallPlugin(paths);
            }

            e.Handled = true;
        }

        private void OnNavigationRequested(object sender, string pageTag)
        {
            // 如果导航到QuickAccess页面，则刷新自定义按钮数据
            if (pageTag == "QuickAccess")
            {
                viewModel.LoadCustomButtons();
            }
        }

        // 在控件卸载时取消事件订阅
        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            ModernDialog.NavigationRequested -= OnNavigationRequested;
        }
    }
}
