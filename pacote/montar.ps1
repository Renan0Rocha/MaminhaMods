# Gera em dist\<versão> os três arquivos de uma versão, que o publicar.ps1 põe no GitHub:
#   BoplMorePlayers.zip                 o que os jogadores baixam. Leva o Instalar.msi e o Desinstalar.msi (dois cliques e pronto) e,
#                                       ao lado, os mesmos arquivos (BepInEx\, winhttp.dll, doorstop_config.ini), para copiar à mão
#   BoplMorePlayers.dll e versao.txt    o que o mod já instalado procura para se atualizar (src\Updates)
# Traz o BepInEx do cache do Thunderstore Mod Manager (pacote oficial 5.4.2305, sem alterações).
param(
    [string]$BepInEx = "$env:APPDATA\Thunderstore Mod Manager\DataFolder\BoplBattle\cache\BepInEx-BepInExPack\5.4.2305\BepInExPack"
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
$dll = "$raiz\src\bin\Release\BoplMorePlayers.dll"

dotnet build "$raiz\src" -c Release -p:BoplProfile=none -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'A compilação falhou.' }

$versao = (Get-Item $dll).VersionInfo.FileVersion -replace '\.0$', ''

# A primeira frase da versão no CHANGELOG.md aparece embaixo do botão ATUALIZAR, onde cabem umas três linhas.
$historico = Get-Content -Raw -Encoding UTF8 "$raiz\CHANGELOG.md"
$novidades = [regex]::Match($historico, "(?m)^## $([regex]::Escape($versao))\b[^\n]*\n\s*(?<frase>[^\s#-][^\n]*?)\s*$").Groups['frase'].Value
if (-not $novidades) { throw "Escreva no CHANGELOG.md o que mudou na $versao, começando por uma frase." }
if ($novidades.Length -gt 90) { throw "A frase da $versao no CHANGELOG.md tem $($novidades.Length) letras; no menu do jogo cabem 90." }

$saida = "$raiz\dist\$versao"
$montagem = "$saida\zip"
# -Force: o OneDrive deixa como somente leitura as pastas que já sincronizou.
if (Test-Path $saida) { Remove-Item -Recurse -Force $saida }
New-Item -ItemType Directory -Force "$montagem\BepInEx\core", "$montagem\BepInEx\config", "$montagem\BepInEx\plugins" | Out-Null
Copy-Item "$BepInEx\winhttp.dll", "$BepInEx\doorstop_config.ini" $montagem
Copy-Item "$BepInEx\BepInEx\core\*.dll", "$PSScriptRoot\LICENCAS.txt" "$montagem\BepInEx\core"
Copy-Item $dll "$montagem\BepInEx\plugins"
Copy-Item "$PSScriptRoot\BepInEx.cfg" "$montagem\BepInEx\config"

# O Instalar vem primeiro porque leva tudo o que está na pasta neste momento. Sempre do zero, para nunca levar uma DLL de uma
# montagem anterior.
foreach ($nome in 'Instalar', 'Desinstalar') {
    dotnet build "$PSScriptRoot\Instaladores.wixproj" -c Release -v q --nologo --no-incremental "-p:Nome=$nome" "-p:Versao=$versao" "-p:Arquivos=$montagem"
    if ($LASTEXITCODE -ne 0) { throw "Não consegui criar o $nome.msi." }
    Copy-Item "$PSScriptRoot\bin\Release\$nome.msi" $montagem
}

& "$env:SystemRoot\System32\tar.exe" -a -c -f "$saida\BoplMorePlayers.zip" -C $montagem (Get-ChildItem $montagem -Name)
if ($LASTEXITCODE -ne 0) { throw 'Não consegui criar o ZIP.' }
Remove-Item -Recurse -Force $montagem

Copy-Item $dll $saida
$sha256 = (Get-FileHash $dll).Hash
[IO.File]::WriteAllText("$saida\versao.txt", "versao=$versao`nsha256=$sha256`nnovidades=$novidades`n")

Write-Output "$saida\BoplMorePlayers.zip ($([math]::Round((Get-Item "$saida\BoplMorePlayers.zip").Length / 1MB, 1)) MB)"
Write-Output "BoplMorePlayers.dll SHA256 $sha256"
