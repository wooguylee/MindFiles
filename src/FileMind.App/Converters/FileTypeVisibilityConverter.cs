using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FileMind.Core.Models;

namespace FileMind.App.Converters;

public sealed class FileTypeVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not FileTypeKind fileType || parameter is not string expected)
        {
            return Visibility.Collapsed;
        }

        var matches = expected
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(item => Enum.TryParse<FileTypeKind>(item, ignoreCase: true, out var parsed) && parsed == fileType);

        return matches ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
