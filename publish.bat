@echo off
set CONF=%1
if "%CONF%"=="" set CONF=Release
pushd Maestro
dotnet publish -r win-x64 -c %CONF% --self-contained true --verbosity detailed .\Maestro.csproj -o "..\out\publish\%CONF%"
IF %ERRORLEVEL% NEQ 0 exit /B %ERRORLEVEL%
popd
REM data
if not exist "%CD%\out\publish\%CONF%\Data" mkdir "%CD%\out\publish\%CONF%\Data"
if not exist "%CD%\out\publish\%CONF%\Data\TipOfTheDay" mkdir "%CD%\out\publish\%CONF%\Data\TipOfTheDay"
copy /Y "%CD%\Maestro\Data\TipOfTheDay\en.xml" "%CD%\out\publish\%CONF%\Data\TipOfTheDay"
REM copy addins
REM ExtendedObjectModels
if not exist "%CD%\out\publish\%CONF%\AddIns\ExtendedObjectModels" mkdir "%CD%\out\publish\%CONF%\AddIns\ExtendedObjectModels"
copy /Y "%CD%\Maestro.AddIn.ExtendedObjectModels\bin\%CONF%\Maestro.AddIn.ExtendedObjectModels.dll" "%CD%\out\publish\%CONF%\AddIns\ExtendedObjectModels"
copy /Y "%CD%\Maestro.AddIn.ExtendedObjectModels\bin\%CONF%\Manifest.addin" "%CD%\out\publish\%CONF%\AddIns\ExtendedObjectModels"
REM Rest
if not exist "%CD%\out\publish\%CONF%\AddIns\Rest" mkdir "%CD%\out\publish\%CONF%\AddIns\Rest"
copy /Y "%CD%\Maestro.AddIn.Rest\bin\%CONF%\Maestro.AddIn.Rest.dll" "%CD%\out\publish\%CONF%\AddIns\Rest"
copy /Y "%CD%\Maestro.AddIn.Rest\bin\%CONF%\Manifest.addin" "%CD%\out\publish\%CONF%\AddIns\Rest"
copy /Y "%CD%\Maestro.AddIn.Rest\bin\%CONF%\RestSharp.*" "%CD%\out\publish\%CONF%\AddIns\Rest"
REM Local
if exist "%CD%\out\publish\%CONF%\AddIns\Local" rd /s /q "%CD%\out\publish\%CONF%\AddIns\Local"
mkdir "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\Maestro.AddIn.Local.dll" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\OSGeo.MapGuide.Portable.*" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\OSGeo.MapGuide.Foundation.*" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\OSGeo.MapGuide.PlatformBase.*" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\OSGeo.MapGuide.Geometry.*" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\OSGeo.MapGuide.Viewer.*" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\OSGeo.MapGuide.MaestroAPI.Local.*" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\Manifest.addin" "%CD%\out\publish\%CONF%\AddIns\Local"
copy /Y "%CD%\Maestro.AddIn.Local\bin\%CONF%\Platform.ini" "%CD%\out\publish\%CONF%\AddIns\Local"
xcopy /s /y "%CD%\Maestro.AddIn.Local\bin\%CONF%\runtimes\win-x64\native\*.dll" "%CD%\out\publish\%CONF%\AddIns\Local"
xcopy /s /y /i "%CD%\Maestro.AddIn.Local\Dictionaries" "%CD%\out\publish\%CONF%\AddIns\Local\Dictionaries"
xcopy /s /y /i "%CD%\Maestro.AddIn.Local\bin\%CONF%\Dictionaries" "%CD%\out\publish\%CONF%\AddIns\Local\Dictionaries"
xcopy /s /y /i "%CD%\Maestro.AddIn.Local\bin\%CONF%\FDO" "%CD%\out\publish\%CONF%\AddIns\Local\FDO"
xcopy /s /y /i "%CD%\Maestro.AddIn.Local\bin\%CONF%\Resources" "%CD%\out\publish\%CONF%\AddIns\Local\Resources"
xcopy /s /y /i "%CD%\Maestro.AddIn.Local\bin\%CONF%\Schema" "%CD%\out\publish\%CONF%\AddIns\Local\Schema"
REM Scripting
if not exist "%CD%\out\publish\%CONF%\AddIns\Scripting" mkdir "%CD%\out\publish\%CONF%\AddIns\Scripting"
copy /Y "%CD%\Maestro.AddIn.Scripting\bin\%CONF%\Maestro.AddIn.Scripting.dll" "%CD%\out\publish\%CONF%\AddIns\Scripting"
copy /Y "%CD%\Maestro.AddIn.Scripting\bin\%CONF%\Manifest.addin" "%CD%\out\publish\%CONF%\AddIns\Scripting"