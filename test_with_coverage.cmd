dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=cobertura Core.sln
if not exist codecov mkdir codecov
reportgenerator.exe -reports:%CD%\OSGeo.MapGuide.MaestroAPI.Tests\coverage.net10.0-windows.cobertura.xml -targetdir:%CD%\codecov