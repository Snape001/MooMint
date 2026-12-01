import Foundation

struct PayrollSettings: Codable, Equatable {
    var dailyRate = Decimal(200)
    var startDate = Calendar.current.startOfDay(for: Date())
    var workStart = 9 * 60
    var workEnd = 18 * 60
    var lunchEnabled = false
    var lunchStart = 12 * 60
    var lunchEnd = 13 * 60
    var workdayMask = 31

    func validate() throws {
        guard dailyRate >= 0, dailyRate <= Decimal(string: "1000000000000")! else {
            throw PayrollError.invalid("请输入 0 至 1 万亿元之间的日薪。")
        }
        guard workStart >= 0, workStart < 1440, workEnd <= 1440, workEnd > workStart else {
            throw PayrollError.invalid("下班时间须晚于上班时间，且在同一天内。")
        }
        guard (0...127).contains(workdayMask) else {
            throw PayrollError.invalid("计薪日设置无效。")
        }
        if lunchEnabled {
            guard lunchStart >= workStart, lunchEnd <= workEnd, lunchEnd > lunchStart,
                  lunchEnd - lunchStart < workEnd - workStart else {
                throw PayrollError.invalid("午休须位于工作时段内，并保留有效计薪时间。")
            }
        }
    }
}

enum PayrollError: LocalizedError {
    case invalid(String)
    var errorDescription: String? {
        switch self { case .invalid(let message): return message }
    }
}

enum PayrollStatus: String {
    case beforeStart = "待入职", dayOff = "休息日", beforeWork = "待开工"
    case working = "计薪中", finished = "已下班", lunch = "午休中"
}

struct PayrollResult {
    var today: Decimal = 0
    var total: Decimal = 0
    var progress: Double = 0
    var status: PayrollStatus = .beforeStart
    var countedDays = 0
}

enum Payroll {
    static func calculate(_ settings: PayrollSettings, at now: Date,
                          calendar: Calendar = .current) throws -> PayrollResult {
        try settings.validate()
        let today = calendar.startOfDay(for: now)
        let start = calendar.startOfDay(for: settings.startDate)
        guard today >= start else { return PayrollResult() }
        func scheduled(_ date: Date) -> Bool {
            let mondayIndex = (calendar.component(.weekday, from: date) + 5) % 7
            return date >= start && settings.workdayMask & (1 << mondayIndex) != 0
        }
        let elapsedDays = calendar.dateComponents([.day], from: start, to: today).day!
        let paidDaysPerWeek = (0..<7).filter { settings.workdayMask & (1 << $0) != 0 }.count
        var completed = (elapsedDays / 7) * paidDaysPerWeek
        var day = calendar.date(byAdding: .day, value: (elapsedDays / 7) * 7, to: start)!
        while day < today {
            if scheduled(day) { completed += 1 }
            day = calendar.date(byAdding: .day, value: 1, to: day)!
        }
        var result = PayrollResult(total: settings.dailyRate * Decimal(completed),
                                   status: .dayOff, countedDays: completed)
        guard scheduled(today) else { return result }
        let time = calendar.dateComponents([.hour, .minute, .second, .nanosecond], from: now)
        let second = Double(time.hour! * 3600 + time.minute! * 60 + time.second!)
            + Double(time.nanosecond ?? 0) / 1_000_000_000
        let begin = Double(settings.workStart * 60)
        let end = Double(settings.workEnd * 60)
        result.status = .beforeWork
        guard second >= begin else { return result }
        if second >= end {
            result.today = settings.dailyRate
            result.total += result.today
            result.progress = 1
            result.status = .finished
            result.countedDays += 1
            return result
        }
        var elapsed = second - begin
        var duration = end - begin
        result.status = .working
        if settings.lunchEnabled {
            let lunchStart = Double(settings.lunchStart * 60)
            let lunchEnd = Double(settings.lunchEnd * 60)
            duration -= lunchEnd - lunchStart
            if second >= lunchEnd { elapsed -= lunchEnd - lunchStart }
            else if second >= lunchStart {
                elapsed = lunchStart - begin
                result.status = .lunch
            }
        }
        result.progress = min(1, max(0, elapsed / duration))
        result.today = settings.dailyRate * Decimal(elapsed) / Decimal(duration)
        result.total += result.today
        if result.status == .working || elapsed > 0 { result.countedDays += 1 }
        return result
    }
}

struct SettingsStore {
    var url: URL
    static var standard: SettingsStore {
        let directory = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("MooMint", isDirectory: true)
        return SettingsStore(url: directory.appendingPathComponent("settings.json"))
    }
    func load() throws -> PayrollSettings {
        guard FileManager.default.fileExists(atPath: url.path) else { return PayrollSettings() }
        let settings = try JSONDecoder().decode(PayrollSettings.self, from: Data(contentsOf: url))
        try settings.validate()
        return settings
    }
    func save(_ settings: PayrollSettings) throws {
        try settings.validate()
        let data = try JSONEncoder().encode(settings)
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try data.write(to: url, options: .atomic)
    }
}
