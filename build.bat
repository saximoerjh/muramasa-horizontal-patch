@echo off
chcp 65001 > nul
setlocal

set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [Error] .NET Framework 4.x csc.exe not found.
    exit /b 1
)

if not exist "release" mkdir "release"

set "OUTPUT=release\MuramasaHorizontalPatch.exe"
"%CSC%" /nologo /utf8output /codepage:65001 /target:winexe /optimize+ ^
    /win32icon:"src\skin\Chacha.ico" ^
    /resource:"src\skin\Chacha.ico",Chacha.ico ^
    /resource:"src\skin\Paper.png",Paper.png ^
    /resource:"src\skin\Title.png",Title.png ^
    /resource:"src\skin\Mountain.png",Mountain.png ^
    /resource:"src\scaling\ddraw.dll",WindowScaling.dll ^
    /out:"%OUTPUT%" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll ^
    "src\Janen.cs" "src\Edition.cs" "src\WindowScaling.cs" "src\MuramasaHorizontalPatch.cs"

if errorlevel 1 (
    echo [Error] Compilation failed!
    exit /b 1
)

echo [OK] Built %OUTPUT% successfully!
endlocal
