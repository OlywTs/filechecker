@echo off
chcp 65001 >nul
setlocal

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo [错误] 找不到 csc.exe，请确认已安装 .NET Framework 4.x。
    pause
    exit /b 1
)

echo 正在编译...
"%CSC%" /nologo /codepage:65001 /target:winexe /out:FileArchaeologist.exe /optimize+ /win32icon:assets\app.ico /resource:assets\strata.jpg,FileArchaeologist.strata.jpg /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /recurse:src\*.cs

if %ERRORLEVEL%==0 (
    echo.
    echo 编译成功：FileArchaeologist.exe
) else (
    echo.
    echo 编译失败，请检查上方错误信息。
)
pause
