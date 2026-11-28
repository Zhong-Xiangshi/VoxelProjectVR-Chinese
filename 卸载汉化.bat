@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "GAME_DIR=%%~fI"

echo ==============================================
echo   Voxel Project VR 简体中文汉化补丁 - 卸载程序
echo ==============================================
echo.
echo 游戏目录: %GAME_DIR%

if not exist "%GAME_DIR%\Voxel Project.exe" (
    echo [错误] 未在上一级目录找到 Voxel Project.exe！
    pause
    exit /b 1
)

echo.
echo 正在移除游戏根目录中的汉化补丁文件...
if exist "%GAME_DIR%\winhttp.dll" del /F /Q "%GAME_DIR%\winhttp.dll"
if exist "%GAME_DIR%\doorstop_config.ini" del /F /Q "%GAME_DIR%\doorstop_config.ini"
if exist "%GAME_DIR%\.doorstop_version" del /F /Q "%GAME_DIR%\.doorstop_version"
if exist "%GAME_DIR%\changelog.txt" del /F /Q "%GAME_DIR%\changelog.txt"
if exist "%GAME_DIR%\BepInEx" rmdir /S /Q "%GAME_DIR%\BepInEx"

echo.
echo [完成] 汉化已彻底卸载，游戏已恢复原状！
echo 本目录 ChineseLocalization 中的备份仍会保留。
echo.
pause
