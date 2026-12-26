#!/usr/bin/env bash
# DYD-4871, throwaway, Windows. What `dotnet tool` installs for a tool with a native program, and who finds it by its bare name.
work="$(mktemp -d)"; cd "$work" || exit 1
mkdir -p p/tools/any/win-x64 feed
cp /c/Windows/System32/whoami.exe p/tools/any/win-x64/shimprobe.exe
echo '<DotNetCliTool Version="2"><Commands><Command Name="shimprobe" EntryPoint="shimprobe.exe" Runner="executable" /></Commands></DotNetCliTool>' > p/tools/any/win-x64/DotnetToolSettings.xml
echo '<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"><metadata><id>shimprobe</id><version>1.0.0</version><authors>t</authors><description>t</description><packageTypes><packageType name="DotnetTool" /></packageTypes></metadata></package>' > p/shimprobe.nuspec
(cd p && 7z a -tzip ../feed/shimprobe.1.0.0.nupkg . >/dev/null)
printf '<configuration><packageSources><clear/><add key="only" value="%s"/></packageSources></configuration>\n' "$(cygpath -m "$work/feed")" > nuget.config
dotnet tool install shimprobe --tool-path t; ls t
export PATH="$work/t:$PATH"
echo "Git Bash, bare name:"; bash -c shimprobe; echo "exit $?"
echo "Git Bash, shimprobe.cmd:"; bash -c shimprobe.cmd >/dev/null; echo "exit $?"
echo "PowerShell, bare name:"; pwsh -NoProfile -Command 'shimprobe | Out-Null; $LASTEXITCODE'
