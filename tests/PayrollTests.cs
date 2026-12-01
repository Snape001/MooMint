using System;
using System.Globalization;
using System.IO;
using System.Threading;

namespace MooMint
{
    internal static class PayrollTests
    {
        public static int Main()
        {
            try
            {
                CalculatesDailyPayAndStatus();
                CountsEligibleDaysSinceInternshipStart();
                UsesIndividualWorkdays();
                HandlesMinuteOffsetsAndMidnight();
                ExcludesLunchFromPayAndProgress();
                AllowsLunchAtEitherEndOfTheShift();
                ValidatesSettings();
                ValidatesLunchOnlyWhenEnabled();
                StoresSettingsAndHandlesDamagedFiles();
                StartupRegistrationTests.Run();
                Console.WriteLine("Payroll, settings and startup tests passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void CalculatesDailyPayAndStatus()
        {
            var date = new DateTime(2026, 11, 23);
            var settings = Settings.CreateDefault(date.AddHours(13));

            Equal(date, settings.StartDate, "Default start date");
            Equal(200m, settings.DailyRate, "Default daily pay");
            Equal(31, settings.WorkdayMask, "Default workdays");
            Equal(false, settings.LunchEnabled, "Lunch deduction is opt-in");
            Equal(TimeSpan.FromHours(12), settings.LunchStart, "Default lunch start");
            Equal(TimeSpan.FromHours(13), settings.LunchEnd, "Default lunch end");
            CheckPay(settings, date.AddDays(-1).AddHours(20), 0m, 0m, 0m, PayrollStatus.BeforeStartDate, 0);
            CheckPay(settings, date.AddHours(9).AddTicks(-1), 0m, 0m, 0m, PayrollStatus.BeforeWork, 0);
            CheckPay(settings, date.AddHours(9), 0m, 0m, 0m, PayrollStatus.Working, 1);
            CheckPay(settings, date.AddHours(13).AddMinutes(30), 100m, 100m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, date.AddHours(18), 200m, 200m, 1m, PayrollStatus.Finished);
            CheckPay(settings, date.AddHours(23), 200m, 200m, 1m, PayrollStatus.Finished);
            CheckPay(settings, date.AddDays(1), 0m, 200m, 0m, PayrollStatus.BeforeWork);
        }

        private static void CountsEligibleDaysSinceInternshipStart()
        {
            var settings = Settings.CreateDefault(new DateTime(2026, 11, 25));

            CheckPay(settings, new DateTime(2026, 11, 27, 13, 30, 0), 100m, 500m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, new DateTime(2026, 11, 28, 13, 30, 0), 0m, 600m, 0m, PayrollStatus.DayOff);
            CheckPay(settings, new DateTime(2026, 11, 29, 13, 30, 0), 0m, 600m, 0m, PayrollStatus.DayOff);
            CheckPay(settings, new DateTime(2026, 11, 30, 13, 30, 0), 100m, 700m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, new DateTime(2026, 12, 1, 8, 0, 0), 0m, 800m, 0m, PayrollStatus.BeforeWork);
            CheckPay(settings, new DateTime(2026, 12, 1, 18, 0, 0), 200m, 1000m, 1m, PayrollStatus.Finished);

            settings.WorkdayMask = 127;
            CheckPay(settings, new DateTime(2026, 11, 29, 13, 30, 0), 100m, 900m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, new DateTime(2026, 12, 1, 8, 0, 0), 0m, 1200m, 0m, PayrollStatus.BeforeWork);

            settings.StartDate = new DateTime(2024, 2, 1);
            CheckPay(settings, new DateTime(2024, 2, 29, 18, 0, 0), 200m, 5800m, 1m, PayrollStatus.Finished);
            CheckPay(settings, new DateTime(2024, 3, 1, 8, 0, 0), 0m, 5800m, 0m, PayrollStatus.BeforeWork);

            settings.StartDate = new DateTime(2025, 12, 31);
            CheckPay(settings, new DateTime(2026, 1, 1, 13, 30, 0), 100m, 300m, 0.5m, PayrollStatus.Working, 2);
            settings.StartDate = new DateTime(2000, 1, 1);
            var yearsLater = new DateTime(2026, 12, 1, 8, 0, 0);
            var countedDays = (yearsLater.Date - settings.StartDate).Days;
            CheckPay(settings, yearsLater, 0m, countedDays * 200m, 0m, PayrollStatus.BeforeWork, countedDays);
        }

        private static void UsesIndividualWorkdays()
        {
            var monday = new DateTime(2026, 11, 23);
            var settings = Settings.CreateDefault(monday);

            for (var selectedDay = 0; selectedDay < 7; selectedDay++)
            {
                settings.WorkdayMask = 1 << selectedDay;
                for (var day = 0; day < 7; day++)
                {
                    Equal(day == selectedDay, Payroll.IsScheduledDay(settings, monday.AddDays(day)),
                        "A single workday affects only its own day of the week");
                }
            }

            settings.StartDate = new DateTime(2026, 11, 25, 17, 0, 0);
            settings.WorkdayMask = (1 << 0) | (1 << 2) | (1 << 6);
            Equal(false, Payroll.IsScheduledDay(settings, monday), "Ignore selected days before the start date");
            CheckPay(settings, new DateTime(2026, 11, 25, 13, 30, 0), 100m, 100m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, new DateTime(2026, 11, 27, 13, 30, 0), 0m, 200m, 0m, PayrollStatus.DayOff);
            CheckPay(settings, new DateTime(2026, 11, 29, 13, 30, 0), 100m, 300m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, new DateTime(2026, 11, 30, 13, 30, 0), 100m, 500m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, new DateTime(2026, 12, 1, 13, 30, 0), 0m, 600m, 0m, PayrollStatus.DayOff);
            CheckPay(settings, new DateTime(2026, 12, 2, 13, 30, 0), 100m, 700m, 0.5m, PayrollStatus.Working);

            settings.WorkdayMask = 0;
            CheckPay(settings, new DateTime(2026, 11, 30, 13, 30, 0), 0m, 0m, 0m, PayrollStatus.DayOff);
        }

        private static void HandlesMinuteOffsetsAndMidnight()
        {
            var date = new DateTime(2026, 11, 23);
            var settings = Settings.CreateDefault(date);
            settings.WorkStart = new TimeSpan(9, 20, 0);
            settings.WorkEnd = new TimeSpan(17, 50, 0);
            settings.DailyRate = 210.15m;

            CheckPay(settings, date.AddHours(13).AddMinutes(35), 105.075m, 105.075m, 0.5m, PayrollStatus.Working);

            settings.WorkStart = TimeSpan.Zero;
            settings.WorkEnd = TimeSpan.FromDays(1);
            CheckPay(settings, date.AddHours(12), 105.075m, 105.075m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, date.AddDays(1), 0m, 210.15m, 0m, PayrollStatus.Working);
        }

        private static void ExcludesLunchFromPayAndProgress()
        {
            var date = new DateTime(2026, 11, 30);
            var settings = Settings.CreateDefault(date.AddDays(-7));
            settings.DailyRate = 240m;
            settings.LunchEnabled = true;
            settings.WorkdayMask = (1 << 0) | (1 << 1);

            CheckPay(settings, date.AddHours(8), 0m, 480m, 0m, PayrollStatus.BeforeWork, 2);
            CheckPay(settings, date.AddHours(11), 60m, 540m, 0.25m, PayrollStatus.Working, 3);
            var progressBeforeLunch = (TimeSpan.FromHours(3).Ticks - 1) / (decimal)TimeSpan.FromHours(8).Ticks;
            var payBeforeLunch = settings.DailyRate * progressBeforeLunch;
            CheckPay(settings, date.AddHours(12).AddTicks(-1), payBeforeLunch, 480m + payBeforeLunch,
                progressBeforeLunch, PayrollStatus.Working);
            CheckPay(settings, date.AddHours(12), 90m, 570m, 0.375m, PayrollStatus.LunchBreak, 3);
            CheckPay(settings, date.AddHours(13).AddTicks(-1), 90m, 570m, 0.375m, PayrollStatus.LunchBreak);
            CheckPay(settings, date.AddHours(13), 90m, 570m, 0.375m, PayrollStatus.Working);
            CheckPay(settings, date.AddHours(14), 120m, 600m, 0.5m, PayrollStatus.Working);
            CheckPay(settings, date.AddHours(18), 240m, 720m, 1m, PayrollStatus.Finished, 3);
            CheckPay(settings, date.AddHours(23), 240m, 720m, 1m, PayrollStatus.Finished);
            CheckPay(settings, date.AddDays(1).AddHours(12), 90m, 810m, 0.375m, PayrollStatus.LunchBreak, 4);
            CheckPay(settings, date.AddDays(2).AddHours(12), 0m, 960m, 0m, PayrollStatus.DayOff, 4);
        }

        private static void AllowsLunchAtEitherEndOfTheShift()
        {
            var date = new DateTime(2026, 11, 23);
            var settings = Settings.CreateDefault(date);
            settings.LunchEnabled = true;
            settings.LunchStart = settings.WorkStart;

            CheckPay(settings, date.AddHours(9).AddTicks(-1), 0m, 0m, 0m, PayrollStatus.BeforeWork);
            CheckPay(settings, date.AddHours(9), 0m, 0m, 0m, PayrollStatus.LunchBreak, 0);
            CheckPay(settings, date.AddHours(13), 0m, 0m, 0m, PayrollStatus.Working, 1);
            CheckPay(settings, date.AddHours(15).AddMinutes(30), 100m, 100m, 0.5m, PayrollStatus.Working);

            settings.LunchStart = TimeSpan.FromHours(14);
            settings.LunchEnd = settings.WorkEnd;
            CheckPay(settings, date.AddHours(14), 200m, 200m, 1m, PayrollStatus.LunchBreak);
            CheckPay(settings, date.AddHours(18).AddTicks(-1), 200m, 200m, 1m, PayrollStatus.LunchBreak);
            CheckPay(settings, date.AddHours(18), 200m, 200m, 1m, PayrollStatus.Finished);

            settings.WorkEnd = TimeSpan.FromDays(1);
            settings.LunchEnd = settings.WorkEnd;
            CheckPay(settings, date.AddDays(1).AddTicks(-1), 200m, 200m, 1m, PayrollStatus.LunchBreak, 1);
            CheckPay(settings, date.AddDays(1), 0m, 200m, 0m, PayrollStatus.BeforeWork, 1);
        }

        private static void ValidatesSettings()
        {
            var date = new DateTime(2026, 11, 23);
            var settings = Settings.CreateDefault(date);
            string error;
            Equal(true, settings.TryValidate(out error), "Default settings validation");
            Equal(null, error, "Valid settings error message");

            settings.DailyRate = -1m;
            Equal(false, settings.TryValidate(out error), "Reject negative daily pay");
            Equal(false, string.IsNullOrEmpty(error), "Invalid settings error message");

            settings.DailyRate = decimal.MaxValue;
            Equal(false, settings.TryValidate(out error), "Reject pay that could overflow cumulative earnings");

            settings.DailyRate = 0m;
            settings.WorkEnd = settings.WorkStart;
            Equal(false, settings.TryValidate(out error), "Reject empty work period");

            settings.WorkEnd = TimeSpan.FromDays(1).Add(TimeSpan.FromTicks(1));
            Equal(false, settings.TryValidate(out error), "Reject work period spanning dates");

            settings.WorkEnd = TimeSpan.FromDays(1);
            Equal(true, settings.TryValidate(out error), "Allow work period ending at midnight");

            settings.WorkdayMask = -1;
            Equal(false, settings.TryValidate(out error), "Reject negative workday masks");

            settings.WorkdayMask = 128;
            Equal(false, settings.TryValidate(out error), "Reject workday masks with extra bits");

            settings.WorkdayMask = 0;
            Equal(true, settings.TryValidate(out error), "Allow a schedule with no workdays");
        }

        private static void ValidatesLunchOnlyWhenEnabled()
        {
            var date = new DateTime(2026, 11, 23);
            var settings = Settings.CreateDefault(date);
            string error;
            settings.LunchStart = TimeSpan.FromHours(8);
            settings.LunchEnd = TimeSpan.FromHours(20);
            Equal(true, settings.TryValidate(out error), "Ignore inactive lunch times outside the shift");
            CheckPay(settings, date.AddHours(13).AddMinutes(30), 100m, 100m, 0.5m, PayrollStatus.Working);

            settings.LunchEnabled = true;
            settings.LunchEnd = TimeSpan.FromHours(13);
            Equal(false, settings.TryValidate(out error), "Reject lunch before the shift");
            Equal(true, error.Contains("午休"), "Lunch validation gives a lunch-specific message");

            settings.LunchStart = TimeSpan.FromHours(12);
            settings.LunchEnd = TimeSpan.FromHours(20);
            Equal(false, settings.TryValidate(out error), "Reject lunch after the shift");

            settings.LunchEnd = settings.LunchStart;
            Equal(false, settings.TryValidate(out error), "Reject an empty lunch break");

            settings.LunchEnd = TimeSpan.FromHours(11);
            Equal(false, settings.TryValidate(out error), "Reject lunch with reversed times");

            settings.LunchStart = settings.WorkStart;
            settings.LunchEnd = settings.WorkEnd;
            Equal(false, settings.TryValidate(out error), "Reject a lunch covering the entire shift");
            Equal(true, error.Contains("计薪"), "A whole-shift lunch explains the paid time requirement");
        }

        private static void StoresSettingsAndHandlesDamagedFiles()
        {
            var directory = Path.Combine(Path.GetTempPath(), "MooMintTests-" + Guid.NewGuid().ToString("N"));
            var filePath = Path.Combine(directory, "settings.xml");
            var store = new SettingsStore(filePath);
            var now = new DateTime(2026, 11, 23, 10, 15, 0);
            var originalCulture = Thread.CurrentThread.CurrentCulture;

            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                Equal(now.Date, store.Load(now).StartDate, "Missing settings default start date");

                var settings = Settings.CreateDefault(now.AddDays(-2));
                settings.DailyRate = 345.67m;
                settings.WorkStart = new TimeSpan(8, 5, 0);
                settings.WorkEnd = TimeSpan.FromDays(1);
                settings.LunchEnabled = true;
                settings.LunchStart = new TimeSpan(12, 15, 0);
                settings.LunchEnd = new TimeSpan(13, 45, 0);
                settings.WorkdayMask = (1 << 2) | (1 << 5) | (1 << 6);

                store.Save(settings);
                var loaded = store.Load(now);
                Equal(settings.DailyRate, loaded.DailyRate, "Persisted daily pay");
                Equal(settings.StartDate, loaded.StartDate, "Persisted start date");
                Equal(settings.WorkStart, loaded.WorkStart, "Persisted work start");
                Equal(settings.WorkEnd, loaded.WorkEnd, "Persisted work end");
                Equal(settings.LunchEnabled, loaded.LunchEnabled, "Persisted lunch deduction");
                Equal(settings.LunchStart, loaded.LunchStart, "Persisted lunch start");
                Equal(settings.LunchEnd, loaded.LunchEnd, "Persisted lunch end");
                Equal(settings.WorkdayMask, loaded.WorkdayMask, "Persisted workdays");

                settings.DailyRate = 111.22m;
                settings.LunchEnabled = false;
                settings.LunchStart = TimeSpan.FromHours(8);
                settings.WorkdayMask = 0;
                store.Save(settings);
                loaded = store.Load(now);
                Equal(settings.DailyRate, loaded.DailyRate, "Replacement of existing settings");
                Equal(false, loaded.LunchEnabled, "Persist disabled lunch deduction");
                Equal(settings.LunchStart, loaded.LunchStart, "Keep disabled lunch times outside the shift");
                Equal(0, loaded.WorkdayMask, "Persist a schedule with no workdays");
                Equal(1, Directory.GetFiles(directory).Length, "Temporary files after replacement");

                File.WriteAllText(filePath, "<settings dailyRate=\"99\"");
                Equal(200m, store.Load(now).DailyRate, "Malformed XML falls back to default");

                File.WriteAllText(filePath, "<settings dailyRate=\"-5\" startDate=\"2026-11-21\" workStart=\"09:00:00\" workEnd=\"18:00:00\" weekdaysOnly=\"true\" />");
                Equal(200m, store.Load(now).DailyRate, "Invalid stored values fall back to default");

                store.Save(settings);
                Equal(settings.DailyRate, store.Load(now).DailyRate, "Save after damaged settings");

                const string savedShift = "<settings dailyRate=\"99\" startDate=\"2026-11-21\" workStart=\"09:00:00\" workEnd=\"18:00:00\"";
                File.WriteAllText(filePath, savedShift + " weekdaysOnly=\"true\" />");
                var migrated = store.Load(now);
                Equal(99m, migrated.DailyRate, "Keep the previous daily pay during migration");
                Equal(31, migrated.WorkdayMask, "Migrate the previous weekdays-only schedule");
                Equal(false, migrated.LunchEnabled, "Keep lunch deduction off for an old settings file");
                Equal(TimeSpan.FromHours(12), migrated.LunchStart, "Supply a default lunch start for old settings");
                Equal(TimeSpan.FromHours(13), migrated.LunchEnd, "Supply a default lunch end for old settings");
                CheckPay(migrated, now.Date.AddHours(13).AddMinutes(30), 49.5m, 49.5m, 0.5m, PayrollStatus.Working);
                store.Save(migrated);
                var savedXml = File.ReadAllText(filePath);
                Equal(true, savedXml.Contains("workdayMask=\"31\""), "Save migrated settings in the current format");
                Equal(true, savedXml.Contains("lunchEnabled=\"false\""), "Save migrated settings with lunch deduction disabled");
                Equal(false, savedXml.Contains("weekdaysOnly="), "Omit the legacy schedule field after saving");

                File.WriteAllText(filePath, savedShift + " weekdaysOnly=\"false\" />");
                Equal(127, store.Load(now).WorkdayMask, "Migrate the previous everyday schedule");

                File.WriteAllText(filePath, savedShift + " workdayMask=\"0\" weekdaysOnly=\"false\" />");
                Equal(0, store.Load(now).WorkdayMask, "Prefer the saved mask when both schedule fields exist");

                File.WriteAllText(filePath, savedShift + " workdayMask=\"31\" />");
                loaded = store.Load(now);
                CheckPay(loaded, now.Date.AddHours(13).AddMinutes(30), 49.5m, 49.5m, 0.5m, PayrollStatus.Working);

                File.WriteAllText(filePath, savedShift + " workdayMask=\"31\" lunchEnabled=\"false\" lunchStart=\"invalid\" />");
                Equal(99m, store.Load(now).DailyRate, "Preserve other settings when inactive lunch times are malformed");

                File.WriteAllText(filePath, savedShift + " workdayMask=\"31\" lunchEnabled=\"true\" lunchStart=\"invalid\" />");
                Equal(200m, store.Load(now).DailyRate, "Invalid active lunch times fall back to defaults");

                File.WriteAllText(filePath, savedShift + " workdayMask=\"128\" weekdaysOnly=\"false\" />");
                Equal(200m, store.Load(now).DailyRate, "Invalid workday masks fall back to defaults");

                File.WriteAllText(filePath, savedShift + " />");
                Equal(200m, store.Load(now).DailyRate, "Missing schedule values fall back to defaults");
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = originalCulture;
                File.Delete(filePath);
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory);
                }
            }
        }

        private static void CheckPay(Settings settings, DateTime now, decimal todayPay, decimal monthPay,
            decimal progress, PayrollStatus status, int? countedDays = null)
        {
            var result = Payroll.Calculate(settings, now);
            var dateLabel = now.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
            Equal(todayPay, result.TodayEarned, "Today pay at " + dateLabel);
            Equal(monthPay, result.MonthEarned, "Month pay at " + dateLabel);
            Equal(progress, result.TodayProgress, "Progress at " + dateLabel);
            Equal(status, result.Status, "Status at " + dateLabel);
            if (countedDays.HasValue)
            {
                Equal(countedDays.Value, result.CountedDays, "Counted days at " + dateLabel);
            }
        }

        private static void Equal<T>(T expected, T actual, string description)
        {
            if (!object.Equals(expected, actual))
            {
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "{0}: expected {1}, got {2}", description, expected, actual));
            }
        }
    }
}
