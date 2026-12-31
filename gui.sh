command dotnet tool restore
command dotnet build src/30-Host/Wtq.Host.Gui/Wtq.Host.Gui.csproj -c Debug
command dotnet tool run \
	blazor-hmr \
	--project src/30-Host/Wtq.Host.Gui/Wtq.Host.Gui.csproj \
	--devserver \
	--launch-profile Run \
	"$@"