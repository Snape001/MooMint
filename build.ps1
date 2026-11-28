param([switch]$Test)
$ErrorActionPreference = 'Stop'
& powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'installer\Build-Cover.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Installer cover generation failed.' }
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path (Join-Path $framework 'csc.exe'))) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $framework 'csc.exe'
$options = @('/nologo', '/langversion:5', '/codepage:65001', '/warnaserror+', '/optimize+')
$references = 'WindowsBase','PresentationFramework','PresentationCore','UIAutomationTypes' | ForEach-Object {
    '/reference:' + (Join-Path $framework "WPF\$_.dll")
}
$references += 'System.Xaml','System.Windows.Forms','System.Drawing','System.Xml','System.Core' | ForEach-Object {
    '/reference:' + (Join-Path $framework "$_.dll")
}
$sources = (Get-ChildItem (Join-Path $PSScriptRoot 'src\*.cs')).FullName
$exe = Join-Path $PSScriptRoot 'MooMint.exe'
$assets = @(
    '/resource:' + (Join-Path $PSScriptRoot 'src\Dashboard.xaml') + ',MooMint.Dashboard.xaml'
    '/resource:' + (Join-Path $PSScriptRoot 'src\PreferencesFrame.xaml') + ',MooMint.PreferencesFrame.xaml'
    '/resource:' + (Join-Path $PSScriptRoot 'assets\mint-calf.png') + ',MooMint.mint-calf.png'
    '/resource:' + (Join-Path $PSScriptRoot 'assets\MooMint.ico') + ',MooMint.MooMint.ico'
    '/resource:' + (Join-Path $PSScriptRoot 'assets\tray-calf.ico') + ',MooMint.tray-calf.ico'
)
& $compiler @options @references @assets /target:winexe /platform:anycpu "/out:$exe" "/win32icon:$PSScriptRoot\assets\MooMint.ico" "/win32manifest:$PSScriptRoot\src\MooMint.manifest" @sources
if ($LASTEXITCODE -ne 0) { throw 'MooMint build failed.' }
Write-Output "Built $exe"
if ($Test) {
    $testExe = Join-Path ([IO.Path]::GetTempPath()) ('moomint-payroll-tests-' + [Guid]::NewGuid().ToString('N') + '.exe')
    try {
        $testSources = (Get-ChildItem (Join-Path $PSScriptRoot 'tests\*.cs')).FullName
        & $compiler @options /target:exe "/out:$testExe" "$PSScriptRoot\src\Payroll.cs" "$PSScriptRoot\src\StartupRegistration.cs" @testSources
        if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
        & $testExe
        if ($LASTEXITCODE -ne 0) { throw 'Payroll tests failed.' }
    }
    finally {
        if (Test-Path -LiteralPath $testExe) { Remove-Item -LiteralPath $testExe }
    }
}
