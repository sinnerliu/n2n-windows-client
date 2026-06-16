using System;
using System.Windows.Data;
using System.Windows.Media;
using System.Globalization;
using WindowsClient.App.ViewModels;

namespace WindowsClient.App
{
    public sealed class ProfileStatusColorConverter : IMultiValueConverter
    {
        private static readonly Brush GreenBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2DA44E"));
        private static readonly Brush RedBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CF222E"));
        private static readonly Brush GrayBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8C959F"));

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 2)
            {
                return GrayBrush;
            }

            if (!(values[0] is Guid))
            {
                return GrayBrush;
            }

            Guid profileId = (Guid)values[0];
            var viewModel = values[1] as MainWindowViewModel;
            if (viewModel == null)
            {
                return GrayBrush;
            }

            string status = viewModel.GetProfileStatus(profileId);

            if (status == "running")
            {
                return GreenBrush;
            }
            if (status == "error")
            {
                return RedBrush;
            }

            return GrayBrush;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
