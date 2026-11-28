@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
set "PATCH_DIR=%SCRIPT_DIR%Patch"
for %%I in ("%SCRIPT_DIR%..") do set "GAME_DIR=%%~fI"

echo ==============================================
echo   Voxel Project VR 简体中文汉化补丁 - 安装程序
echo ==============================================
echo.
echo 游戏目录: %GAME_DIR%

if not exist "%GAME_DIR%\Voxel Project.exe" (
    echo [错误] 未在上一级目录找到 Voxel Project.exe！
    echo 请确保 ChineseLocalization 文件夹位于游戏根目录下。
    pause
    exit /b 1
)

echo.
echo 正在将汉化补丁文件复制到游戏根目录...
xcopy "%PATCH_DIR%\*" "%GAME_DIR%\" /E /Y /I >nul
if errorlevel 1 (
    echo [错误] 复制文件失败，请确认游戏未在运行且有写入权限。
    pause
    exit /b 1
)

echo.
echo [完成] 汉化安装成功！
echo 现在直接从 Steam 启动游戏即可自动加载中文汉化。
echo 原游戏文件未被修改，随时可运行卸载汉化.bat一键还原。
echo.
pause
