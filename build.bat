@echo off
echo ==================================================
echo   n2n Windows Client .NET 3.5 Build Script
echo ==================================================
echo.

set MSBUILD_PATH=C:\Windows\Microsoft.NET\Framework\v3.5\msbuild.exe
set SOLUTION_PATH=WindowsClient.sln
set OUTPUT_EXE=WindowsClient.App\bin\Release-v35\n2n-client-v35.exe
set TARGET_DIR=build-output

if not exist "%MSBUILD_PATH%" (
    echo [ERROR] MSBuild path not found: %MSBUILD_PATH%
    exit /b 1
)

echo [1/2] Compiling solution using MSBuild (Release)...
"%MSBUILD_PATH%" "%SOLUTION_PATH%" /t:Rebuild /p:Configuration=Release /v:m

if %ERRORLEVEL% neq 0 (
    echo [ERROR] Build failed.
    exit /b %ERRORLEVEL%
)

echo.
echo [2/2] Extracting single-file executable...

if not exist "%OUTPUT_EXE%" (
    echo [ERROR] Could not find output executable: %OUTPUT_EXE%
    exit /b 1
)

if not exist "%TARGET_DIR%" (
    mkdir "%TARGET_DIR%"
)

copy /y "%OUTPUT_EXE%" "%TARGET_DIR%\n2n-client-v35.exe" > nul

echo.
echo ==================================================
echo   Build and package completed successfully!
echo   Single file: %CD%\%TARGET_DIR%\n2n-client-v35.exe
echo ==================================================
echo.

exit /b 0
