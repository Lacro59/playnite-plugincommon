using Playnite.SDK;
using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace CommonPlayniteShared.Converters
{
    /// <summary>
    /// Formats a session <see cref="DateTime"/> for list display: Playnite last-played date options plus local short time.
    /// Relative labels (Today, Yesterday, weekday) keep the suffix so same-day sessions stay distinguishable.
    /// Values are converted to local time before formatting (plugin session timestamps are UTC).
    /// </summary>
    public class DateTimeToSessionConverter : MarkupExtension, IValueConverter
    {
        /// <summary>
        /// Shared instance for code usage.
        /// </summary>
        public static DateTimeToSessionConverter Instance { get; } = new DateTimeToSessionConverter();

        /// <inheritdoc />
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            DateTime? session = null;
            if (value is DateTime dateTime)
            {
                if (dateTime == default(DateTime))
                {
                    return string.Empty;
                }

                session = dateTime.ToLocalTime();
            }
            else if (value == null)
            {
                return ResourceProvider.GetString(LOC.Never);
            }

            if (session == null)
            {
                return ResourceProvider.GetString(LOC.Never);
            }

            DateFormattingOptions options = parameter as DateFormattingOptions;
            if (options == null)
            {
                options = PlayniteDateFormats.LastPlayed;
            }

            string datePart = session.Value.ToDisplayString(options);
            string timePart = session.Value.ToString(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern);
            return string.Format(CultureInfo.CurrentCulture, "{0} {1}", datePart, timePart);
        }

        /// <inheritdoc />
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return this;
        }
    }
}
