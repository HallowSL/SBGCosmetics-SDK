@echo off
setlocal
rem Copies the guides in the wiki folder next to this file to the GitHub wiki of SBGCosmetics-SDK and pushes them.
rem Needs Git (https://git-scm.com). The first time, create one page on the GitHub Wiki tab by hand so the wiki exists.

set "WIKI_URL=https://github.com/HallowSL/SBGCosmetics-SDK.wiki.git"
set "SRC=%~dp0wiki"
set "WORK=%TEMP%\SBGCosmetics-SDK-wiki"

where git >nul 2>nul
if errorlevel 1 (
    echo Git is not installed or not on PATH. Get it from https://git-scm.com and run this again.
    goto :fail
)
if not exist "%SRC%\Home.md" (
    echo Can't find the guides: "%SRC%\Home.md" is missing.
    goto :fail
)

if exist "%WORK%" rmdir /s /q "%WORK%"
echo Downloading the wiki...
git clone --quiet "%WIKI_URL%" "%WORK%"
if errorlevel 1 (
    echo.
    echo Couldn't download the wiki. If it's the first time, open
    echo   https://github.com/HallowSL/SBGCosmetics-SDK/wiki
    echo click "Create the first page", save it, then run this again.
    goto :fail
)

echo Copying guides...
copy /y "%SRC%\*.md" "%WORK%\" >nul

pushd "%WORK%"
rem commit as HallowSL in this copy only (works even when Git has no global name/email)
git config user.name "HallowSL"
git config user.email "HallowSL@users.noreply.github.com"
git add -A
git diff --cached --quiet
if not errorlevel 1 (
    echo The wiki is already up to date.
    popd
    goto :done
)
git commit --quiet -m "Update wiki from the SDK guides"
if errorlevel 1 (
    popd
    echo Couldn't save the changes, nothing was uploaded.
    goto :fail
)
echo Uploading...
git push --quiet
if errorlevel 1 (
    popd
    echo Upload failed. Check that you're signed in to GitHub as HallowSL.
    goto :fail
)
popd
echo Done: https://github.com/HallowSL/SBGCosmetics-SDK/wiki

:done
rmdir /s /q "%WORK%" 2>nul
pause
exit /b 0

:fail
pause
exit /b 1
