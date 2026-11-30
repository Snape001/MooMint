import AppKit
import SwiftUI
import Combine
import ServiceManagement

private typealias ViewState<Value> = SwiftUI.State<Value>

func money(_ value: Decimal) -> String {
    let formatter = NumberFormatter()
    formatter.numberStyle = .decimal
    formatter.minimumFractionDigits = 2
    formatter.maximumFractionDigits = 2
    formatter.locale = Locale(identifier: "zh_CN")
    return formatter.string(from: NSDecimalNumber(decimal: value)) ?? "0.00"
}

@MainActor
final class PayrollModel: ObservableObject {
    @Published var settings: PayrollSettings
    @Published var result = PayrollResult()
    @Published var storageError: String?
    let store: SettingsStore

    init(store: SettingsStore = .standard) {
        self.store = store
        do { settings = try store.load() }
        catch {
            settings = PayrollSettings()
            storageError = "无法读取已保存的设置，当前使用默认值。\n\(error.localizedDescription)"
        }
        refresh()
    }

    func refresh() {
        do { result = try Payroll.calculate(settings, at: Date()) }
        catch { storageError = error.localizedDescription }
    }

    func save(_ next: PayrollSettings) throws {
        try store.save(next)
        settings = next
        storageError = nil
        refresh()
    }
}

enum CardLayout {
    static let size = NSSize(width: 340, height: 210)
    // This area matches the two 26-point header buttons and their spacing.
    static let controls = NSRect(x: 264, y: 167, width: 64, height: 30)
}

struct DashboardView: View {
    @Environment(\.accessibilityReduceTransparency) private var reduceTransparency
    @ObservedObject var model: PayrollModel
    var openSettings: () -> Void
    var hide: () -> Void

    private let primary = Color(white: 0.92)
    private let secondary = Color(white: 0.86).opacity(0.72)

    var body: some View {
        VStack(spacing: 8) {
            HStack(spacing: 7) {
                Image(systemName: "leaf.fill")
                    .font(.system(size: 15, weight: .medium)).foregroundStyle(secondary)
                    .frame(width: 20, height: 24)
                Text("MooMint").font(.system(size: 16, weight: .semibold))
                Spacer(minLength: 0)
                Button(action: openSettings) {
                    Image(systemName: "slider.horizontal.3").frame(width: 26, height: 24)
                }.help("计薪设置").accessibilityLabel("计薪设置")
                Button(action: hide) {
                    Image(systemName: "minus").frame(width: 26, height: 24)
                }.help("隐藏卡片，可从菜单栏重新显示").accessibilityLabel("隐藏卡片")
            }
            .frame(height: 24).buttonStyle(.plain)
            .font(.system(size: 12, weight: .medium))
            ZStack(alignment: .topLeading) {
                HStack(alignment: .top, spacing: 0) {
                    VStack(alignment: .leading, spacing: 5) {
                        HStack(spacing: 7) {
                            Text("今日薪资").font(.system(size: 11, weight: .medium))
                            Circle().fill(secondary.opacity(0.7)).frame(width: 3, height: 3)
                            Text(model.result.status.rawValue).font(.system(size: 10))
                        }.foregroundStyle(secondary)
                        HStack(alignment: .firstTextBaseline, spacing: 3) {
                            Text("¥").font(.system(size: 20, weight: .light))
                            Text(money(model.result.today))
                                .font(.system(size: 38, weight: .light))
                                .monospacedDigit().lineLimit(1).minimumScaleFactor(0.4)
                                .contentTransition(.numericText())
                        }
                        .accessibilityElement(children: .ignore)
                        .accessibilityLabel("今日薪资 \(money(model.result.today)) 元")
                    }.padding(.top, 4)
                    Spacer(minLength: 0)
                    if let calf = Bundle.main.image(forResource: "mint-calf") {
                        Image(nsImage: calf).resizable().interpolation(.high).scaledToFit()
                            .frame(width: 94, height: 82)
                            .shadow(color: .black.opacity(0.16), radius: 3, x: 0, y: 2)
                            .accessibilityHidden(true)
                    }
                }
                HStack(spacing: 8) {
                    GeometryReader { geometry in
                        ZStack(alignment: .leading) {
                            Capsule().fill(primary.opacity(0.13))
                            Capsule().fill(primary.opacity(0.72))
                                .frame(width: max(0, geometry.size.width * model.result.progress))
                        }
                    }.frame(height: 3)
                    Text(String(format: "%.1f%%", model.result.progress * 100))
                        .font(.system(size: 9, design: .monospaced)).frame(width: 39, alignment: .trailing)
                }
                .foregroundStyle(secondary).padding(.bottom, 2)
                .frame(maxHeight: .infinity, alignment: .bottom)
            }.frame(height: 90)
            HStack(alignment: .bottom) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("本月累计").font(.system(size: 10, weight: .medium)).foregroundStyle(secondary)
                    HStack(alignment: .firstTextBaseline, spacing: 4) {
                        Text("¥").font(.system(size: 13, weight: .light)).foregroundStyle(secondary)
                        Text(money(model.result.month))
                            .font(.system(size: 23, weight: .regular)).monospacedDigit()
                            .lineLimit(1).minimumScaleFactor(0.5).contentTransition(.numericText())
                    }
                }
                Spacer(minLength: 6)
                Text("已计薪 \(model.result.countedDays) 天").font(.system(size: 10))
                    .foregroundStyle(secondary).padding(.bottom, 4)
            }
            .padding(.top, 7).frame(maxWidth: .infinity).frame(height: 48)
            .overlay(alignment: .top) { Rectangle().fill(primary.opacity(0.13)).frame(height: 0.5) }
        }
        .padding(16).frame(width: CardLayout.size.width, height: CardLayout.size.height)
        .foregroundStyle(primary)
        .background(Color.black.opacity(reduceTransparency ? 0.80 : 0.10), in: RoundedRectangle(cornerRadius: 24))
        .overlay {
            RoundedRectangle(cornerRadius: 24)
                .strokeBorder(LinearGradient(colors: [.white.opacity(0.34), .white.opacity(0.10), .white.opacity(0.23)],
                                             startPoint: .topLeading, endPoint: .bottomTrailing), lineWidth: 0.7)
        }
        .environment(\.colorScheme, .dark)
    }
}

final class CardDragView: NSView {
    private var initialPointer: NSPoint?
    private var initialOrigin: NSPoint?

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func hitTest(_ point: NSPoint) -> NSView? {
        let local = convert(point, from: superview)
        guard bounds.contains(local), !CardLayout.controls.contains(local) else { return nil }
        return self
    }

    override func mouseDown(with event: NSEvent) {
        guard let window else { return }
        initialPointer = window.convertPoint(toScreen: event.locationInWindow)
        initialOrigin = window.frame.origin
        NSCursor.closedHand.set()
    }

    override func mouseDragged(with event: NSEvent) {
        guard let window, let initialPointer, let initialOrigin else { return }
        let pointer = window.convertPoint(toScreen: event.locationInWindow)
        window.setFrameOrigin(NSPoint(x: initialOrigin.x + pointer.x - initialPointer.x,
                                      y: initialOrigin.y + pointer.y - initialPointer.y))
    }

    override func mouseUp(with event: NSEvent) {
        initialPointer = nil
        initialOrigin = nil
        NSCursor.arrow.set()
    }
}

final class CardContentView: NSView {
    let materialView = NSVisualEffectView()
    let dragSurface = CardDragView()
    init(dashboard: DashboardView) {
        super.init(frame: NSRect(origin: .zero, size: CardLayout.size))
        wantsLayer = true
        layer?.backgroundColor = NSColor.clear.cgColor
        layer?.cornerRadius = 24
        layer?.masksToBounds = true
        materialView.frame = bounds
        materialView.autoresizingMask = [.width, .height]
        materialView.material = .hudWindow
        materialView.blendingMode = .behindWindow
        materialView.state = .active
        materialView.appearance = NSAppearance(named: .darkAqua)
        materialView.alphaValue = 0.35
        addSubview(materialView)
        let hosting = NSHostingView(rootView: dashboard)
        hosting.frame = bounds
        hosting.autoresizingMask = [.width, .height]
        addSubview(hosting)
        dragSurface.frame = bounds
        dragSurface.autoresizingMask = [.width, .height]
        addSubview(dragSurface)
    }
    required init?(coder: NSCoder) { nil }
}

struct SettingsView: View {
    private let ink = Color(white: 0.91)
    private let muted = Color(white: 0.67)
    private let paper = Color(white: 0.14)
    @ViewState private var draft: PayrollSettings
    @ViewState private var rate: String
    @ViewState private var start: String
    @ViewState private var end: String
    @ViewState private var lunchStart: String
    @ViewState private var lunchEnd: String
    @ViewState private var loginEnabled: Bool
    @ViewState private var error = ""
    var save: (PayrollSettings, Bool) throws -> Void
    var cancel: () -> Void

    init(settings: PayrollSettings, loginEnabled: Bool,
         save: @escaping (PayrollSettings, Bool) throws -> Void, cancel: @escaping () -> Void) {
        _draft = State(initialValue: settings)
        _rate = State(initialValue: NSDecimalNumber(decimal: settings.dailyRate).stringValue)
        _start = State(initialValue: Self.time(settings.workStart))
        _end = State(initialValue: Self.time(settings.workEnd))
        _lunchStart = State(initialValue: Self.time(settings.lunchStart))
        _lunchEnd = State(initialValue: Self.time(settings.lunchEnd))
        _loginEnabled = State(initialValue: loginEnabled)
        self.save = save
        self.cancel = cancel
    }

    static func time(_ minutes: Int) -> String { String(format: "%02d:%02d", minutes / 60, minutes % 60) }
    static func minutes(_ value: String) throws -> Int {
        let parts = value.trimmingCharacters(in: .whitespaces).split(separator: ":", omittingEmptySubsequences: false)
        guard parts.count == 2, let hour = Int(parts[0]), let minute = Int(parts[1]),
              (0...24).contains(hour), (0...59).contains(minute), hour < 24 || minute == 0 else {
            throw PayrollError.invalid("请输入有效的 24 小时时间，例如 09:00 或 18:30。")
        }
        return hour * 60 + minute
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 20) {
            Text("计薪设置").font(.system(size: 24, weight: .semibold))
            VStack(alignment: .leading, spacing: 15) {
                HStack {
                    Text("实习开始日期")
                    Spacer()
                    DatePicker("", selection: $draft.startDate, displayedComponents: .date).labelsHidden()
                }
                HStack {
                    Text("日薪（元）")
                    Spacer()
                    TextField("200", text: $rate).frame(width: 165)
                        .accessibilityLabel("日薪（元）")
                }
                HStack {
                    Text("计薪日")
                    Spacer()
                    ForEach(0..<7, id: \.self) { index in
                        let selected = draft.workdayMask & (1 << index) != 0
                        Button {
                            draft.workdayMask ^= 1 << index
                        } label: {
                            Text(["一", "二", "三", "四", "五", "六", "日"][index])
                                .frame(width: 27, height: 28)
                                .background(selected ? ink : .clear, in: RoundedRectangle(cornerRadius: 7))
                                .foregroundStyle(selected ? paper : ink)
                                .overlay(RoundedRectangle(cornerRadius: 7).stroke(ink.opacity(0.2)))
                        }.buttonStyle(.plain)
                            .accessibilityLabel("星期\(["一", "二", "三", "四", "五", "六", "日"][index])")
                            .accessibilityValue(selected ? "计薪" : "休息")
                    }
                }.padding(.vertical, 6)
                timeRow("工作时段", begin: $start, finish: $end)
                Toggle("午休不计薪", isOn: $draft.lunchEnabled)
                if draft.lunchEnabled { timeRow("午休时段", begin: $lunchStart, finish: $lunchEnd) }
                Divider().padding(.vertical, 8)
                Toggle("登录时启动 MooMint", isOn: $loginEnabled)
                Text("卡片可拖到桌面任意位置，位置会自动保存。")
                    .font(.system(size: 11)).foregroundStyle(muted).padding(.top, 8)
            }
            .textFieldStyle(.roundedBorder)
            .frame(maxWidth: .infinity)
            if !error.isEmpty { Text(error).font(.system(size: 12)).foregroundStyle(.red).fixedSize(horizontal: false, vertical: true) }
            Spacer(minLength: 0)
            HStack {
                Spacer()
                Button("取消", action: cancel).keyboardShortcut(.cancelAction)
                Button("保存设置", action: persist).keyboardShortcut(.defaultAction).buttonStyle(.borderedProminent).tint(ink)
            }
        }
        .padding(26).frame(width: 535, height: 550)
        .foregroundStyle(ink).background(paper)
        .environment(\.colorScheme, .dark)
    }

    func timeRow(_ label: String, begin: Binding<String>, finish: Binding<String>) -> some View {
        HStack {
            Text(label)
            Spacer()
            TextField("09:00", text: begin).frame(width: 80).accessibilityLabel("\(label)开始")
            Text("—").foregroundStyle(muted)
            TextField("18:00", text: finish).frame(width: 80).accessibilityLabel("\(label)结束")
        }
    }

    func persist() {
        do {
            let rateText = rate.trimmingCharacters(in: .whitespaces)
            guard rateText.range(of: #"^\d+(\.\d{1,2})?$"#, options: .regularExpression) != nil,
                  let parsed = Decimal(string: rateText, locale: Locale(identifier: "en_US_POSIX")) else {
                throw PayrollError.invalid("日薪请输入非负金额，最多两位小数。")
            }
            draft.dailyRate = parsed
            draft.workStart = try Self.minutes(start)
            draft.workEnd = try Self.minutes(end)
            if draft.lunchEnabled {
                draft.lunchStart = try Self.minutes(lunchStart)
                draft.lunchEnd = try Self.minutes(lunchEnd)
            }
            try draft.validate()
            try save(draft, loginEnabled)
        } catch { self.error = error.localizedDescription }
    }
}

final class CardWindow: NSWindow {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
}

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    let model = PayrollModel()
    var card: CardWindow!
    var preferences: NSWindow?
    var statusItem: NSStatusItem!
    var timer: Timer?
    var hidden = false
    var restoringPosition = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        if ProcessInfo.processInfo.arguments.contains("--render-preview") {
            renderPreview()
            return
        }
        let duplicates = NSRunningApplication.runningApplications(withBundleIdentifier: Bundle.main.bundleIdentifier ?? "com.snape001.MooMint")
            .filter { $0.processIdentifier != ProcessInfo.processInfo.processIdentifier }
        if let running = duplicates.first {
            running.activate(options: [])
            NSApp.terminate(nil)
            return
        }
        if !FileManager.default.fileExists(atPath: model.store.url.path) {
            do { try model.store.save(model.settings) }
            catch { model.storageError = "无法保存首次启动设置。\n\(error.localizedDescription)" }
        }
        configureMenu()
        card = CardWindow(contentRect: NSRect(x: 0, y: 0, width: CardLayout.size.width, height: CardLayout.size.height),
                          styleMask: [.borderless], backing: .buffered, defer: false)
        card.title = "MooMint · 桌面薪资卡片"
        card.isReleasedWhenClosed = false
        card.isOpaque = false
        card.backgroundColor = .clear
        card.hasShadow = true
        card.isMovableByWindowBackground = false
        card.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
        card.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
        card.contentView = CardContentView(dashboard: DashboardView(model: model, openSettings: openSettings, hide: hideCard))
        restorePosition()
        card.delegate = self
        card.orderFrontRegardless()
        timer = Timer(timeInterval: 0.5, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated {
                guard let self, !self.hidden else { return }
                self.refresh()
            }
        }
        RunLoop.main.add(timer!, forMode: .common)
        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(woke), name: NSWorkspace.didWakeNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(screenChanged), name: NSApplication.didChangeScreenParametersNotification, object: nil)
        refresh()
        if ProcessInfo.processInfo.arguments.contains("--smoke-test") {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.3) { self.smokeTest() }
        } else if let error = model.storageError { showError(error) }
    }

    func configureMenu() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let button = statusItem.button {
            button.image = NSImage(systemSymbolName: "leaf.fill", accessibilityDescription: "MooMint")
        }
        let menu = NSMenu()
        menu.addItem(withTitle: "显示桌面卡片", action: #selector(showCard), keyEquivalent: "")
        menu.addItem(withTitle: "隐藏桌面卡片", action: #selector(hideCard), keyEquivalent: "")
        menu.addItem(.separator())
        menu.addItem(withTitle: "计薪设置…", action: #selector(openSettings), keyEquivalent: ",")
        menu.addItem(.separator())
        menu.addItem(withTitle: "退出 MooMint", action: #selector(quit), keyEquivalent: "q")
        for item in menu.items { item.target = self }
        statusItem.menu = menu
        let mainMenu = NSMenu()
        let appMenu = NSMenu()
        appMenu.addItem(withTitle: "退出 MooMint", action: #selector(quit), keyEquivalent: "q").target = self
        let appItem = NSMenuItem()
        appItem.submenu = appMenu
        mainMenu.addItem(appItem)
        let editMenu = NSMenu(title: "编辑")
        for (title, action, key) in [("撤销", Selector(("undo:")), "z"), ("剪切", #selector(NSText.cut(_:)), "x"),
                                      ("复制", #selector(NSText.copy(_:)), "c"), ("粘贴", #selector(NSText.paste(_:)), "v"),
                                      ("全选", #selector(NSText.selectAll(_:)), "a")] {
            editMenu.addItem(withTitle: title, action: action, keyEquivalent: key)
        }
        let editItem = NSMenuItem(title: "编辑", action: nil, keyEquivalent: "")
        editItem.submenu = editMenu
        mainMenu.addItem(editItem)
        NSApp.mainMenu = mainMenu
    }

    func refresh() {
        model.refresh()
        statusItem?.button?.toolTip = "MooMint · 今日 ¥\(money(model.result.today)) · 本月 ¥\(money(model.result.month))"
    }

    func restorePosition() {
        restoringPosition = true
        defer { restoringPosition = false }
        let size = card.frame.size
        var origin: NSPoint
        if let saved = UserDefaults.standard.string(forKey: "cardOrigin") { origin = NSPointFromString(saved) }
        else {
            let screen = NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
            origin = NSPoint(x: screen.minX + 28, y: screen.maxY - size.height - 28)
        }
        let frame = NSRect(origin: origin, size: size)
        let screen = NSScreen.screens.first { $0.visibleFrame.intersects(frame) } ?? NSScreen.main
        if let visible = screen?.visibleFrame {
            origin.x = min(max(origin.x, visible.minX), max(visible.minX, visible.maxX - size.width))
            origin.y = min(max(origin.y, visible.minY), max(visible.minY, visible.maxY - size.height))
        }
        card.setFrameOrigin(origin)
    }

    func windowDidMove(_ notification: Notification) {
        guard !restoringPosition, notification.object as? NSWindow === card else { return }
        UserDefaults.standard.set(NSStringFromPoint(card.frame.origin), forKey: "cardOrigin")
    }
    @objc func woke() { refresh() }
    @objc func screenChanged() { if card != nil { restorePosition() } }
    @objc func hideCard() { hidden = true; card.orderOut(nil) }
    @objc func showCard() { hidden = false; refresh(); card.orderFrontRegardless() }
    @objc func quit() { NSApp.terminate(nil) }

    @objc func openSettings() {
        if let preferences { preferences.makeKeyAndOrderFront(nil); NSApp.activate(); return }
        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 535, height: 550),
                              styleMask: [.titled, .closable], backing: .buffered, defer: false)
        window.title = "MooMint · 计薪设置"
        window.isReleasedWhenClosed = false
        window.contentView = NSHostingView(rootView: SettingsView(settings: model.settings,
            loginEnabled: SMAppService.mainApp.status == .enabled || SMAppService.mainApp.status == .requiresApproval,
            save: { [weak self] next, login in
                guard let self else { return }
                let previous = self.model.settings
                try self.model.save(next)
                do { try self.setLoginEnabled(login) }
                catch {
                    try? self.model.save(previous)
                    throw error
                }
                self.preferences?.close()
                self.preferences = nil
                self.refresh()
            }, cancel: { [weak self] in self?.preferences?.close(); self?.preferences = nil }))
        window.center()
        preferences = window
        window.delegate = self
        NSApp.activate()
        window.makeKeyAndOrderFront(nil)
    }

    func setLoginEnabled(_ enabled: Bool) throws {
        let status = SMAppService.mainApp.status
        if enabled {
            if status != .enabled && status != .requiresApproval { try SMAppService.mainApp.register() }
            if SMAppService.mainApp.status == .requiresApproval { SMAppService.openSystemSettingsLoginItems() }
        } else if status == .enabled || status == .requiresApproval { try SMAppService.mainApp.unregister() }
    }

    func windowWillClose(_ notification: Notification) {
        if notification.object as? NSWindow === preferences { preferences = nil }
    }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showCard()
        return false
    }
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }
    func showError(_ text: String) {
        let alert = NSAlert()
        alert.messageText = "MooMint 设置读取失败"
        alert.informativeText = text
        alert.addButton(withTitle: "打开设置")
        alert.addButton(withTitle: "稍后处理")
        NSApp.activate()
        if alert.runModal() == .alertFirstButtonReturn { openSettings() }
    }

    func testDragging() {
        guard let content = card.contentView as? CardContentView else { preconditionFailure() }
        // Test the view that actually receives mouse input above the SwiftUI content.
        for point in [NSPoint(x: 65, y: 187), NSPoint(x: 150, y: 115), NSPoint(x: 290, y: 115)] {
            precondition(content.hitTest(point) === content.dragSurface)
        }
        for point in [NSPoint(x: 283, y: 186), NSPoint(x: 314, y: 186)] {
            precondition(content.hitTest(point) !== content.dragSurface)
        }
        let previousPosition = card.frame.origin
        let savedPosition = UserDefaults.standard.object(forKey: "cardOrigin")
        defer {
            card.setFrameOrigin(previousPosition)
            if let savedPosition { UserDefaults.standard.set(savedPosition, forKey: "cardOrigin") }
            else { UserDefaults.standard.removeObject(forKey: "cardOrigin") }
        }
        func event(_ type: NSEvent.EventType, at point: NSPoint) -> NSEvent {
            NSEvent.mouseEvent(with: type, location: point, modifierFlags: [], timestamp: 0,
                               windowNumber: card.windowNumber, context: nil, eventNumber: 0,
                               clickCount: 1, pressure: 1)!
        }
        let down = event(.leftMouseDown, at: NSPoint(x: 100, y: 100))
        let drag = event(.leftMouseDragged, at: NSPoint(x: 148, y: 124))
        content.dragSurface.mouseDown(with: down)
        content.dragSurface.mouseDragged(with: drag)
        content.dragSurface.mouseUp(with: drag)
        let moved = NSPoint(x: previousPosition.x + 48, y: previousPosition.y + 24)
        precondition(card.frame.origin == moved)
        RunLoop.current.run(until: Date().addingTimeInterval(0.1))
        let saved = UserDefaults.standard.string(forKey: "cardOrigin")!
        precondition(NSPointFromString(saved) == moved)
        restoringPosition = true
        card.setFrameOrigin(previousPosition)
        restoringPosition = false
        restorePosition()
        precondition(card.frame.origin == moved)
        print("Passed drag hit-testing, mouse drag, saved position and position restore checks.")
    }

    func smokeTest() {
        precondition(card.isVisible && card.frame.size == NSSize(width: CardLayout.size.width, height: CardLayout.size.height))
        precondition(card.level.rawValue < NSWindow.Level.normal.rawValue)
        precondition(!card.isOpaque && card.alphaValue == 1)
        guard let content = card.contentView as? CardContentView else { preconditionFailure() }
        precondition(content.materialView.blendingMode == .behindWindow)
        precondition(content.materialView.state == .active)
        precondition(content.materialView.material == .hudWindow)
        precondition(content.materialView.alphaValue == 0.35)
        precondition(content.subviews.first === content.materialView)
        precondition(content.layer?.masksToBounds == true)
        testDragging()
        hideCard()
        precondition(hidden && !card.isVisible)
        showCard()
        precondition(!hidden && card.isVisible)
        openSettings()
        precondition(preferences?.isVisible == true)
        preferences?.close()
        precondition(preferences == nil)
        openSettings()
        precondition(preferences?.isVisible == true)
        preferences?.close()
        var saves = 0
        let editor = SettingsView(settings: model.settings, loginEnabled: false,
            save: { settings, login in
                try settings.validate()
                precondition(!login)
                saves += 1
            }, cancel: {})
        editor.persist()
        precondition(saves == 1)
        precondition(statusItem.menu?.items.count == 6)
        print("Passed translucent material, desktop window, visibility, settings reopen, save entry point and menu checks.")
        NSApp.terminate(nil)
    }

    func renderPreview() {
        let arguments = ProcessInfo.processInfo.arguments
        guard let index = arguments.firstIndex(of: "--render-preview"), arguments.indices.contains(index + 1) else {
            NSApp.terminate(nil); return
        }
        let preview = PayrollModel(store: SettingsStore(url: FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)))
        preview.result = PayrollResult(today: 75, month: 3075, progress: 0.375, status: .lunch, countedDays: 16)
        do {
            let window = NSWindow(contentRect: NSRect(origin: .zero, size: CardLayout.size),
                                  styleMask: [.borderless], backing: .buffered, defer: false)
            window.isOpaque = false
            window.backgroundColor = .clear
            let content = CardContentView(dashboard: DashboardView(model: preview, openSettings: {}, hide: {}))
            window.contentView = content
            window.orderFrontRegardless()
            content.layoutSubtreeIfNeeded()
            RunLoop.current.run(until: Date().addingTimeInterval(0.3))
            guard let bitmap = content.bitmapImageRepForCachingDisplay(in: content.bounds) else {
                throw PayrollError.invalid("无法渲染预览")
            }
            content.cacheDisplay(in: content.bounds, to: bitmap)
            try bitmap.representation(using: .png, properties: [:])!
                .write(to: URL(fileURLWithPath: arguments[index + 1]))
            window.orderOut(nil)
            if let settingsIndex = arguments.firstIndex(of: "--render-settings"), arguments.indices.contains(settingsIndex + 1) {
                let content = SettingsView(settings: preview.settings, loginEnabled: false, save: { _, _ in }, cancel: {})
                let hosting = NSHostingView(rootView: content)
                let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 535, height: 550),
                                      styleMask: [.borderless], backing: .buffered, defer: false)
                window.contentView = hosting
                window.orderFrontRegardless()
                hosting.layoutSubtreeIfNeeded()
                RunLoop.current.run(until: Date().addingTimeInterval(0.2))
                guard let bitmap = hosting.bitmapImageRepForCachingDisplay(in: hosting.bounds) else {
                    throw PayrollError.invalid("无法渲染设置")
                }
                hosting.cacheDisplay(in: hosting.bounds, to: bitmap)
                try bitmap.representation(using: .png, properties: [:])!
                    .write(to: URL(fileURLWithPath: arguments[settingsIndex + 1]))
                window.orderOut(nil)
            }
            print("Rendered MooMint previews.")
        } catch { fputs("\(error)\n", stderr) }
        NSApp.terminate(nil)
    }
}

@main
struct MooMintApplication {
    @MainActor static func main() {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        let delegate = AppDelegate()
        app.delegate = delegate
        app.run()
        withExtendedLifetime(delegate) {}
    }
}
