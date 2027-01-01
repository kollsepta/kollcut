# Building KollCut Beta 1.7.1

Use PowerShell on x64 Windows with .NET Framework 4.8 and the .NET 10 SDK. Run from the repository root.

~~~powershell
.\build.ps1 -BuildOnly -PublicBuild
dotnet publish GpuWorker/Worker.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -o Distribution/worker
.\Distribution\build.ps1
.\Distribution\pack.ps1 -PackageOnly
~~~

Extract the generated ZIP into a writable folder and run KollCut.exe to install the media dependencies. The editor executable alone needs these files alongside it. The package script expects fresh output paths.

For a development executable, run `.\build.ps1 -BuildOnly` and copy the resulting Dev executable into the installed Runtime directory. Keep a separate copy of your projects for testing.

Please identify modified builds as unofficial so testers know which version they are running.
When distributing a build, include its matching source archive or a direct link to it alongside the download. See LICENSE.md for the full terms.
