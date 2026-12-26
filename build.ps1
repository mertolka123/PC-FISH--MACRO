$ErrorActionPreference = 'Stop'
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw "C# compiler not found: $compiler"
}
& $compiler /nologo /target:winexe /win32icon:pc_fish.ico /out:pc_fish_macro.exe /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /resource:aquarium_header.png,AquariumHeader /resource:breeding_header.png,BreedingHeader /resource:picker_header.png,PickerHeader /resource:basic_label.png,BasicLabel /resource:common_label.png,CommonLabel pc_fish_scanner.cs
if ($LASTEXITCODE -ne 0) { throw "Compile failed with exit code $LASTEXITCODE" }
Write-Host 'Built pc_fish_macro.exe'
