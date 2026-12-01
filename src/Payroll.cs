using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace MooMint
{
    public sealed class Settings
    {
        internal const int WeekdayMask = 31;
        internal const int EveryDayMask = 127;

        // Reserve room for cumulative pay across the complete DateTime range.
        private static readonly decimal MaximumDailyRate = decimal.MaxValue / 3652059m;

        public decimal DailyRate { get; set; }
        public DateTime StartDate { get; set; }
        public TimeSpan WorkStart { get; set; }
        public TimeSpan WorkEnd { get; set; }
        public bool LunchEnabled { get; set; }
        public TimeSpan LunchStart { get; set; }
        public TimeSpan LunchEnd { get; set; }
        // Bit zero is Monday, and bit six is Sunday.
        public int WorkdayMask { get; set; }

        public Settings()
        {
            LunchStart = TimeSpan.FromHours(12);
            LunchEnd = TimeSpan.FromHours(13);
        }

        public static Settings CreateDefault()
        {
            return CreateDefault(DateTime.Now);
        }

        public static Settings CreateDefault(DateTime localNow)
        {
            return new Settings
            {
                DailyRate = 200m,
                StartDate = localNow.Date,
                WorkStart = TimeSpan.FromHours(9),
                WorkEnd = TimeSpan.FromHours(18),
                WorkdayMask = WeekdayMask
            };
        }

        public bool TryValidate(out string error)
        {
            var day = TimeSpan.FromDays(1);
            if (DailyRate < 0m || DailyRate > MaximumDailyRate)
            {
                error = "请输入有效的非负日薪。";
                return false;
            }

            if (WorkStart < TimeSpan.Zero || WorkStart >= day || WorkEnd > day)
            {
                error = "工作起止时间须在同一天内。";
                return false;
            }

            if (WorkEnd <= WorkStart)
            {
                error = "下班时间须晚于上班时间。";
                return false;
            }

            if (LunchEnabled)
            {
                if (LunchStart < WorkStart || LunchEnd > WorkEnd || LunchStart >= LunchEnd)
                {
                    error = "午休须在工作时段内，且结束时间须晚于开始时间。";
                    return false;
                }

                if (LunchStart == WorkStart && LunchEnd == WorkEnd)
                {
                    error = "扣除午休后须保留计薪时间。";
                    return false;
                }
            }

            if (WorkdayMask < 0 || WorkdayMask > EveryDayMask)
            {
                error = "工作日设置无效。";
                return false;
            }

            error = null;
            return true;
        }
    }

    public enum PayrollStatus
    {
        BeforeStartDate,
        DayOff,
        BeforeWork,
        Working,
        Finished,
        LunchBreak
    }

    public sealed class PayrollResult
    {
        internal PayrollResult(decimal todayEarned, decimal monthEarned, decimal todayProgress, PayrollStatus status, int countedDays)
        {
            TodayEarned = todayEarned;
            MonthEarned = monthEarned;
            TodayProgress = todayProgress;
            Status = status;
            CountedDays = countedDays;
        }

        public decimal TodayEarned { get; private set; }
        // Kept for existing callers; now represents pay since StartDate.
        public decimal MonthEarned { get; private set; }
        public decimal TodayProgress { get; private set; }
        public PayrollStatus Status { get; private set; }
        public int CountedDays { get; private set; }
    }

    public static class Payroll
    {
        public static PayrollResult Calculate(Settings settings, DateTime localNow)
        {
            if (settings == null)
            {
                throw new ArgumentNullException("settings");
            }

            string error;
            if (!settings.TryValidate(out error))
            {
                throw new ArgumentException(error, "settings");
            }

            var today = localNow.Date;
            var startDate = settings.StartDate.Date;
            if (today < startDate)
            {
                return new PayrollResult(0m, 0m, 0m, PayrollStatus.BeforeStartDate, 0);
            }

            var elapsedDays = (today - startDate).Days;
            var paidDaysPerWeek = 0;
            for (var dayIndex = 0; dayIndex < 7; dayIndex++)
            {
                if ((settings.WorkdayMask & (1 << dayIndex)) != 0) paidDaysPerWeek++;
            }
            var completedDays = (elapsedDays / 7) * paidDaysPerWeek;
            for (var date = startDate.AddDays((elapsedDays / 7) * 7); date < today; date = date.AddDays(1))
            {
                if (IsScheduledDay(settings, date)) completedDays++;
            }

            var completedPay = settings.DailyRate * completedDays;
            if (!IsScheduledDay(settings, today))
            {
                return new PayrollResult(0m, completedPay, 0m, PayrollStatus.DayOff, completedDays);
            }

            var now = localNow.TimeOfDay;
            if (now < settings.WorkStart)
            {
                return new PayrollResult(0m, completedPay, 0m, PayrollStatus.BeforeWork, completedDays);
            }

            if (now >= settings.WorkEnd)
            {
                return new PayrollResult(settings.DailyRate, completedPay + settings.DailyRate, 1m, PayrollStatus.Finished,
                    completedDays + 1);
            }

            var elapsed = now - settings.WorkStart;
            var workDuration = settings.WorkEnd - settings.WorkStart;
            var status = PayrollStatus.Working;
            if (settings.LunchEnabled)
            {
                var lunchDuration = settings.LunchEnd - settings.LunchStart;
                workDuration -= lunchDuration;
                if (now >= settings.LunchEnd)
                {
                    elapsed -= lunchDuration;
                }
                else if (now >= settings.LunchStart)
                {
                    elapsed = settings.LunchStart - settings.WorkStart;
                    status = PayrollStatus.LunchBreak;
                }
            }

            var progress = elapsed.Ticks / (decimal)workDuration.Ticks;
            var todayEarned = settings.DailyRate * progress;
            var countedDays = status == PayrollStatus.Working || elapsed > TimeSpan.Zero ? completedDays + 1 : completedDays;
            return new PayrollResult(todayEarned, completedPay + todayEarned, progress, status, countedDays);
        }

        internal static bool IsScheduledDay(Settings settings, DateTime date)
        {
            var mondayBasedDayIndex = ((int)date.DayOfWeek + 6) % 7;
            return date.Date >= settings.StartDate.Date && (settings.WorkdayMask & (1 << mondayBasedDayIndex)) != 0;
        }
    }

    public sealed class SettingsStore
    {
        private const string DateFormat = "yyyy-MM-dd";
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public SettingsStore()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MooMint", "settings.xml"))
        {
        }

        public SettingsStore(string filePath)
        {
            FilePath = Path.GetFullPath(filePath);
        }

        public string FilePath { get; private set; }

        public Settings Load()
        {
            return Load(DateTime.Now);
        }

        public Settings Load(DateTime localNow)
        {
            try
            {
                var readerSettings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    MaxCharactersInDocument = 16384
                };
                var document = new XmlDocument { XmlResolver = null };
                using (var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var reader = XmlReader.Create(stream, readerSettings))
                {
                    document.Load(reader);
                }

                var root = document.DocumentElement;
                decimal dailyRate;
                DateTime startDate;
                TimeSpan workStart;
                TimeSpan workEnd;
                int workdayMask;
                var rateFormat = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
                if (root != null && root.Name == "settings"
                    && decimal.TryParse(root.GetAttribute("dailyRate"), rateFormat, Invariant, out dailyRate)
                    && DateTime.TryParseExact(root.GetAttribute("startDate"), DateFormat, Invariant, DateTimeStyles.None, out startDate)
                    && TimeSpan.TryParseExact(root.GetAttribute("workStart"), "c", Invariant, out workStart)
                    && TimeSpan.TryParseExact(root.GetAttribute("workEnd"), "c", Invariant, out workEnd)
                    && TryReadWorkdayMask(root, out workdayMask))
                {
                    var settings = new Settings
                    {
                        DailyRate = dailyRate,
                        StartDate = startDate,
                        WorkStart = workStart,
                        WorkEnd = workEnd,
                        WorkdayMask = workdayMask
                    };
                    string error;
                    if (TryReadLunch(root, settings) && settings.TryValidate(out error))
                    {
                        return settings;
                    }
                }
            }
            catch (IOException)
            {
                return Settings.CreateDefault(localNow);
            }
            catch (UnauthorizedAccessException)
            {
                return Settings.CreateDefault(localNow);
            }
            catch (XmlException)
            {
                return Settings.CreateDefault(localNow);
            }

            return Settings.CreateDefault(localNow);
        }

        private static bool TryReadWorkdayMask(XmlElement root, out int workdayMask)
        {
            if (root.HasAttribute("workdayMask"))
            {
                return int.TryParse(root.GetAttribute("workdayMask"), NumberStyles.None, Invariant, out workdayMask);
            }

            bool weekdaysOnly;
            var valid = bool.TryParse(root.GetAttribute("weekdaysOnly"), out weekdaysOnly);
            workdayMask = weekdaysOnly ? Settings.WeekdayMask : Settings.EveryDayMask;
            return valid;
        }

        private static bool TryReadLunch(XmlElement root, Settings settings)
        {
            bool lunchEnabled;
            if (root.HasAttribute("lunchEnabled"))
            {
                if (!bool.TryParse(root.GetAttribute("lunchEnabled"), out lunchEnabled))
                {
                    return false;
                }

                settings.LunchEnabled = lunchEnabled;
            }

            TimeSpan lunchStart;
            TimeSpan lunchEnd;
            var hasLunchStart = TimeSpan.TryParseExact(root.GetAttribute("lunchStart"), "c", Invariant, out lunchStart);
            var hasLunchEnd = TimeSpan.TryParseExact(root.GetAttribute("lunchEnd"), "c", Invariant, out lunchEnd);
            if (hasLunchStart)
            {
                settings.LunchStart = lunchStart;
            }

            if (hasLunchEnd)
            {
                settings.LunchEnd = lunchEnd;
            }

            return !settings.LunchEnabled || (hasLunchStart && hasLunchEnd);
        }

        public void Save(Settings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException("settings");
            }

            string error;
            if (!settings.TryValidate(out error))
            {
                throw new ArgumentException(error, "settings");
            }

            var directory = Path.GetDirectoryName(FilePath);
            Directory.CreateDirectory(directory);
            var temporaryPath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            var temporaryFileCreated = false;
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    temporaryFileCreated = true;
                    var writerSettings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
                    using (var writer = XmlWriter.Create(stream, writerSettings))
                    {
                        writer.WriteStartElement("settings");
                        writer.WriteAttributeString("dailyRate", settings.DailyRate.ToString(Invariant));
                        writer.WriteAttributeString("startDate", settings.StartDate.ToString(DateFormat, Invariant));
                        writer.WriteAttributeString("workStart", settings.WorkStart.ToString("c", Invariant));
                        writer.WriteAttributeString("workEnd", settings.WorkEnd.ToString("c", Invariant));
                        writer.WriteAttributeString("lunchEnabled", settings.LunchEnabled ? "true" : "false");
                        writer.WriteAttributeString("lunchStart", settings.LunchStart.ToString("c", Invariant));
                        writer.WriteAttributeString("lunchEnd", settings.LunchEnd.ToString("c", Invariant));
                        writer.WriteAttributeString("workdayMask", settings.WorkdayMask.ToString(Invariant));
                        writer.WriteEndElement();
                    }

                    stream.Flush(true);
                }

                ReplaceSettingsFile(temporaryPath);
                temporaryFileCreated = false;
            }
            finally
            {
                if (temporaryFileCreated)
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        private void ReplaceSettingsFile(string temporaryPath)
        {
            if (!File.Exists(FilePath))
            {
                try
                {
                    File.Move(temporaryPath, FilePath);
                    return;
                }
                catch (IOException)
                {
                    // Another instance may have saved its settings while this file was being written.
                    if (!File.Exists(FilePath))
                    {
                        throw;
                    }
                }
            }

            File.Replace(temporaryPath, FilePath, null, ignoreMetadataErrors: true);
        }
    }
}
