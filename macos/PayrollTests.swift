import Foundation

@main
struct PayrollTests {
    static func main() throws {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = TimeZone(identifier: "Asia/Shanghai")!
        func date(_ value: String) -> Date {
            let formatter = DateFormatter()
            formatter.calendar = calendar
            formatter.timeZone = calendar.timeZone
            formatter.dateFormat = "yyyy-MM-dd HH:mm:ss"
            return formatter.date(from: value)!
        }
        var checks = 0
        func verify(_ settings: PayrollSettings, _ time: String, _ today: Decimal,
                    _ total: Decimal, _ status: PayrollStatus, _ days: Int) throws {
            let actual = try Payroll.calculate(settings, at: date(time), calendar: calendar)
            precondition(abs(NSDecimalNumber(decimal: actual.today - today).doubleValue) < 0.000001, time)
            precondition(abs(NSDecimalNumber(decimal: actual.total - total).doubleValue) < 0.000001, time)
            precondition(actual.status == status && actual.countedDays == days, time)
            checks += 1
        }
        var settings = PayrollSettings()
        settings.startDate = date("2026-11-23 00:00:00")
        try verify(settings, "2026-11-22 18:00:00", 0, 0, .beforeStart, 0)
        try verify(settings, "2026-11-23 08:59:59", 0, 0, .beforeWork, 0)
        try verify(settings, "2026-11-23 09:00:00", 0, 0, .working, 1)
        try verify(settings, "2026-11-23 13:30:00", 100, 100, .working, 1)
        try verify(settings, "2026-11-23 18:00:00", 200, 200, .finished, 1)
        try verify(settings, "2026-11-28 13:30:00", 0, 1000, .dayOff, 5)
        try verify(settings, "2026-12-01 08:00:00", 0, 1200, .beforeWork, 6)
        settings.dailyRate = 240
        settings.lunchEnabled = true
        settings.workdayMask = 3
        try verify(settings, "2026-11-30 11:00:00", 60, 540, .working, 3)
        try verify(settings, "2026-11-30 12:00:00", 90, 570, .lunch, 3)
        try verify(settings, "2026-11-30 12:59:59", 90, 570, .lunch, 3)
        try verify(settings, "2026-11-30 13:00:00", 90, 570, .working, 3)
        try verify(settings, "2026-11-30 18:00:00", 240, 720, .finished, 3)
        try verify(settings, "2026-12-01 12:00:00", 90, 810, .lunch, 4)
        settings.workdayMask = 0
        try verify(settings, "2026-11-30 12:00:00", 0, 0, .dayOff, 0)
        settings.workdayMask = 127
        settings.startDate = date("2024-02-01 00:00:00")
        try verify(settings, "2024-02-29 18:00:00", 240, 6960, .finished, 29)
        settings.lunchEnabled = false
        settings.workStart = 0
        settings.workEnd = 1440
        try verify(settings, "2024-03-01 12:00:00", 120, 7080, .working, 30)
        settings.startDate = date("2025-12-31 00:00:00")
        settings.workStart = 9 * 60
        settings.workEnd = 18 * 60
        try verify(settings, "2026-01-01 13:30:00", 120, 360, .working, 2)
        settings.workdayMask = 0
        try verify(settings, "2026-12-01 13:30:00", 0, 0, .dayOff, 0)
        settings.workdayMask = 127
        settings.startDate = date("2000-01-01 00:00:00")
        let yearsLater = date("2026-12-01 08:00:00")
        let dayCount = calendar.dateComponents([.day], from: settings.startDate, to: yearsLater).day!
        try verify(settings, "2026-12-01 08:00:00", 0, Decimal(dayCount) * 240, .beforeWork, dayCount)
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: directory) }
        let store = SettingsStore(url: directory.appendingPathComponent("settings.json"))
        try store.save(settings)
        let firstLoad = try store.load()
        precondition(firstLoad == settings)
        settings.dailyRate = 180
        try store.save(settings)
        let secondLoad = try store.load()
        precondition(secondLoad == settings)
        settings.lunchEnabled = true
        settings.lunchStart = 0
        settings.lunchEnd = 1440
        do {
            try settings.validate()
            fatalError("Whole-shift lunch must fail")
        } catch PayrollError.invalid { checks += 1 }
        print("Passed \(checks) payroll scenarios and settings persistence checks.")
    }
}
