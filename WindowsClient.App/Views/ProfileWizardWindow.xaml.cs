using System.Windows;
using System.Windows.Controls;
using WindowsClient.App.ViewModels;
using WindowsClient.Core.Models;

namespace WindowsClient.App.Views
{
    public partial class ProfileWizardWindow : Window
    {
        public ProfileWizardWindow(ProfileWizardViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        public ProfileWizardWindow()
        {
            InitializeComponent();
        }

        public ProfileModel SavedProfile { get; private set; }

        private void SaveButton_OnClick(object sender, RoutedEventArgs e)
        {
            var viewModel = DataContext as ProfileWizardViewModel;
            if (viewModel == null)
            {
                return;
            }

            SavedProfile = viewModel.BuildProfile();
            DialogResult = true;
            Close();
        }

        private void StepsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var listBox = sender as ListBox;
            if (listBox == null) return;

            var index = listBox.SelectedIndex;
            if (index < 0) return;

            ScrollToStep(index);
        }

        private void ScrollToStep(int index)
        {
            FrameworkElement targetElement = null;
            switch (index)
            {
                case 0: targetElement = Step0Header; break;
                case 1: targetElement = Step1Header; break;
                case 2: targetElement = Step2Header; break;
                case 3: targetElement = Step3Header; break;
            }

            if (targetElement == null) return;

            try
            {
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new System.Action(() =>
                {
                    try
                    {
                        var transform = targetElement.TransformToVisual(WizardScrollViewer);
                        var position = transform.Transform(new Point(0, 0));
                        var newOffset = WizardScrollViewer.VerticalOffset + position.Y;
                        WizardScrollViewer.ScrollToVerticalOffset(newOffset);
                    }
                    catch
                    {
                        // 忽略布局尚未加载完时的转换异常
                    }
                }));
            }
            catch
            {
                // 忽略 Dispatcher 异常
            }
        }
    }
}
