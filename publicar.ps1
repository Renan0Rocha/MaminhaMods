# Publica no GitHub a versão que está em src\Plugin.cs. Quem já tem o mod passa a ver o botão ATUALIZAR no menu do jogo, e o link de
# baixar do README passa a trazer a versão nova.
#
# Antes: mudar a constante Version, escrever no CHANGELOG.md o que mudou e fazer o commit. Se algo falhar no meio, corrija e rode de
# novo: a versão só aparece para os outros no final, com todos os arquivos no lugar.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
Set-Location $PSScriptRoot

function Confirm-Comando([string]$erro) { if ($LASTEXITCODE -ne 0) { throw $erro } }

$projeto = (dotnet msbuild src\BoplMorePlayers.csproj -getProperty:Version -getProperty:RepositoryUrl | ConvertFrom-Json).Properties
Confirm-Comando 'Não consegui ler o src\BoplMorePlayers.csproj.'
$versao = $projeto.Version
if (-not $projeto.RepositoryUrl) { throw 'Falta o RepositoryUrl no src\BoplMorePlayers.csproj: é onde o mod procura as atualizações.' }

if (git status --porcelain) { throw 'Há mudanças sem commit. O que vai para os jogadores tem de ser o que está no Git.' }
gh auth status | Out-Null
Confirm-Comando 'Entre na sua conta com: gh auth login'
$publicadas = @(gh release list --limit 100 --json tagName --jq '.[].tagName')
Confirm-Comando 'Não consegui consultar as versões publicadas.'
if ($publicadas -contains "v$versao") { throw "A $versao já foi publicada. Aumente a constante Version em src\Plugin.cs." }

dotnet test tests\BoplMorePlayers.Tests -c Release -p:BoplProfile=none -v q --nologo
Confirm-Comando 'Os testes de unidade falharam.'
.\pacote\montar.ps1

$notas = [regex]::Match((Get-Content -Raw -Encoding UTF8 CHANGELOG.md), "(?ms)^## $([regex]::Escape($versao))\b[^\n]*\n(?<notas>.*?)(?=^## |\z)").Groups['notas'].Value.Trim()
# Na página da versão, o GitHub corta a frase em cada quebra de linha; no CHANGELOG.md elas são só a margem do texto.
$notas = $notas -replace '(?<=\S)[ \t]*\r?\n[ \t]*(?=[^\s\-#|>*])', ' '
$arquivoDeNotas = New-TemporaryFile
[IO.File]::WriteAllText($arquivoDeNotas, "$notas`n`n**Primeira instalação ou versão 0.8.0 e anteriores do GitHub?** Baixe o ``BoplMorePlayers.zip``, extraia e abra o Instalar. A partir da 0.9.0 do GitHub, use Atualizar no menu do jogo. No Thunderstore, use o gerenciador de mods.`n")

git push -u origin HEAD
Confirm-Comando 'O git push falhou.'
gh release create "v$versao" "dist\$versao\BoplMorePlayers.zip" "dist\$versao\BoplMorePlayers.dll" "dist\$versao\versao.txt" --title "BoplMorePlayers $versao" --notes-file $arquivoDeNotas --target (git rev-parse HEAD)
Confirm-Comando 'Não consegui publicar a versão.'
Remove-Item $arquivoDeNotas

# O mesmo endereço que o mod consulta.
$noAr = (Invoke-WebRequest -UseBasicParsing "$($projeto.RepositoryUrl)/releases/latest/download/versao.txt").Content
if ($noAr -is [byte[]]) { $noAr = [Text.Encoding]::UTF8.GetString($noAr) }
if ($noAr -notmatch "versao=$([regex]::Escape($versao))\b") { throw "Publiquei, mas o endereço que o mod consulta ainda não mostra a $versao`: $noAr" }
Write-Output "Pronto: a $versao está no ar em $($projeto.RepositoryUrl)/releases/latest"
