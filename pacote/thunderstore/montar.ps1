# Gera em dist\thunderstore o ZIP do Thunderstore, o site de mods da comunidade. O envio é pela página
# https://thunderstore.io/package/create/, com as categorias Mods e AI Generated.
#
# É o mesmo mod do ZIP do GitHub, sem duas partes que lá são trabalho do gerenciador de mods: o atualizador (src\Updates), que as
# regras de lá não aceitam, e o BepInEx. Publique sempre nos dois lugares, porque versões diferentes não entram na mesma sala.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path (Split-Path $PSScriptRoot)
$dll = "$raiz\src\bin\Thunderstore\BoplMorePlayers.dll"

dotnet build "$raiz\src" -c Thunderstore -p:BoplProfile=none -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'A compilação falhou.' }

$versao = (Get-Item $dll).VersionInfo.FileVersion -replace '\.0$', ''
$historico = Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\CHANGELOG.md"
if ($historico -notmatch "(?m)^## $([regex]::Escape($versao))\s*$") { throw "Escreva no pacote\thunderstore\CHANGELOG.md, em inglês, o que mudou na $versao." }

$manifesto = [ordered]@{
    name           = 'BoplMorePlayers'
    version_number = $versao
    website_url    = "$(dotnet msbuild "$raiz\src\BoplMorePlayers.csproj" -getProperty:RepositoryUrl)"
    description    = 'Up to 8 players and 8 teams, online through Steam invites or on the same PC. Less freezing with 5 or more players online. Everyone in the lobby needs the mod.'
    dependencies   = @('BepInEx-BepInExPack-5.4.2305')
}
if ($manifesto.description.Length -gt 250) { throw 'A descrição do pacote passa das 250 letras que o Thunderstore aceita.' }

$saida = "$raiz\dist\thunderstore"
$montagem = "$saida\zip"
# -Force: o OneDrive deixa como somente leitura as pastas que já sincronizou.
if (Test-Path $saida) { Remove-Item -Recurse -Force $saida }
New-Item -ItemType Directory -Force "$montagem\plugins" | Out-Null
Copy-Item $dll "$montagem\plugins"
Copy-Item "$PSScriptRoot\README.md", "$PSScriptRoot\CHANGELOG.md", "$PSScriptRoot\icon.png", "$raiz\LICENSE" $montagem
# Sem a marca de UTF-8 no começo, que o Thunderstore não aceita.
[IO.File]::WriteAllText("$montagem\manifest.json", (ConvertTo-Json $manifesto))

$zip = "$saida\BoplMorePlayers-Thunderstore-$versao.zip"
& "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $montagem (Get-ChildItem $montagem -Name)
if ($LASTEXITCODE -ne 0) { throw 'Não consegui criar o ZIP.' }
Remove-Item -Recurse -Force $montagem

Write-Output "$zip ($([math]::Round((Get-Item $zip).Length / 1KB)) KB)"
Write-Output "BoplMorePlayers.dll SHA256 $((Get-FileHash $dll).Hash)"
