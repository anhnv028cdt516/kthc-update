@echo off
setlocal
title KTHC_Automated_Script

set "SOURCE_KEY_PATH=C:/Caditsys/Ten/Avv"
set "SOURCE_KEY_FILE=TKHanh.key"
set "DEST_KEY_PATH=C:\Caditsys"
set "FINAL_KEY_NAME=Tkh.key"
set "DB_PATH=D:\1.1.LuuDTSoft\Data\3.1.TuyenQuang\BQLDA_VNN_TQ\Data_24/KTHCCLK_24_Bich.mdb"
set "DB_CONFIG_FILE=%DEST_KEY_PATH%\CaseDuLieu_24.txt"
set "FULL_APP_PATH=C:\Program Files (x86)\DTSoft Software Ltd\PhanmemKTHC_24.2\KTHCnet.exe"

rem --- Start of script logic ---

rem Create destination directory if it doesn't exist
if not exist "%DEST_KEY_PATH%\" (
    echo Creating directory: "%DEST_KEY_PATH%"
    mkdir "%DEST_KEY_PATH%"
)

rem Delete old license file if it exists
if exist "%DEST_KEY_PATH%\%FINAL_KEY_NAME%" (
    echo Deleting old license file...
    del /f /q "%DEST_KEY_PATH%\%FINAL_KEY_NAME%" >nul
)

rem Check if source license file exists
if not exist "%SOURCE_KEY_PATH%\%SOURCE_KEY_FILE%" (
    echo.
    echo Loi: Khong tim thay tep ban quyen goc tai: "%SOURCE_KEY_PATH%\%SOURCE_KEY_FILE%".
    echo Vui long kiem tra lai duong dan va ten tep.
    echo.
    pause
    exit /b 2
)

rem Copy the license file
echo Copying license file from "%SOURCE_KEY_PATH%\%SOURCE_KEY_FILE%" to "%DEST_KEY_PATH%\"
xcopy "%SOURCE_KEY_PATH%\%SOURCE_KEY_FILE%" "%DEST_KEY_PATH%\" /Y /Q >nul
if errorlevel 1 (
    echo.
    echo Loi: Khong the sao chep tep.
    echo Vui long kiem tra quyen truy cap thu muc dich.
    echo.
    pause
    exit /b 2
)

rem Rename the copied file
echo Renaming file to "%FINAL_KEY_NAME%"
rename "%DEST_KEY_PATH%\%SOURCE_KEY_FILE%" "%FINAL_KEY_NAME%"
if errorlevel 1 (
    echo.
    echo Loi: Khong the doi ten tep ban quyen.
    echo Vui long kiem tra xem tep co dang duoc su dung hay khong.
    echo.
    pause
    exit /b 2
)

rem Write database path to config file
echo Writing database path to "%DB_CONFIG_FILE%"
@echo %DB_PATH% > "%DB_CONFIG_FILE%"

rem Check if the main application executable exists
if not exist "%FULL_APP_PATH%" (
    echo.
    echo Loi: Khong tim thay tep thuc thi ung dung tai: "%FULL_APP_PATH%".
    echo Vui long kiem tra lai duong dan den tep .exe cua phan mem.
    echo.
    pause
    exit /b 2
)

rem Start the main application
echo Starting application...
start "" "%FULL_APP_PATH%"

endlocal
exit /b 0
