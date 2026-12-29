# Abre várias cópias do jogo neste PC com a Steam simulada (BoplLocalMultiplayer) e resume o resultado.
# Não usa a instalação do mod: cada cópia tem a própria pasta do BepInEx em -Pasta.
param(
    [int]$Copias = 2,
    [ValidateSet('online', 'mapas', 'habilidades', 'local', 'icones', 'atualizar', 'jogar')][string]$Modo = 'online',
    # Modo atualizar: o repositório no GitHub, ou uma pasta (file:///C:/...) com os mesmos caminhos dele a partir de releases/.
    # Vazio: o endereço gravado na DLL do mod.
    [string]$Endereco = '',
    [int]$Rodadas = 3,
    [int]$Partidas = 1,
    [int]$AtrasoUltimo = 0,
    [int]$MembrosAtrasados = 0,
    [int]$EsperaNaSala = 0,
    [string]$Niveis = '',
    # Modo online: em vez de abrir os -Niveis em ordem, deixa só eles na sacola do jogo, e é o sorteio dele que escolhe.
    [switch]$Sorteio,
    # As condições de mapa, uma por rodada e em ordem: 0 = nenhuma, 1 = gravidade baixa, 2 = meteoros, 3 = água subindo ("1,2,3").
    # Vazio: nenhuma. "-1": o sorteio do mod.
    [string]$Condicoes = '',
    [string]$Times = '',
    [string]$Habilidades = '',
    [int]$Jogadores = 8,
    # Modo mapas: grava em cena-NN-0.txt do que é feito cada nível (câmeras, desenhos, materiais, prefabs de plataforma).
    [switch]$DescreveCena,
    # Modo mapas: arquivo com ordens para mudar cores e valores da cena e fotografar cada mudança (SceneTweaks). Pede -ComJanela.
    [string]$Retoques = '',
    [int]$Latencia = 0,
    [int]$Variacao = 0,
    [double]$Perda = 0,
    # Internet de cada um, em ms e na ordem das cópias ("10,15,10,40"): o caminho entre dois jogadores soma o de um com o do outro.
    [string]$Latencias = '',
    [string]$Variacoes = '',
    # "3:150:4": a internet da cópia 3 engasga por 150 ms, em média a cada 4 s. Aceita mais de uma, separadas por vírgula.
    [string]$Engasgo = '',
    # "3:1:10:6": na rodada 1, depois de 10 s, a internet da cópia 3 cai por 6 s. Mais de 10 s é o bastante para a Steam fechar as conexões.
    [string]$Queda = '',
    # "4:25": cada quadro da cópia 4 gasta 25 ms a mais de processador, como em um PC fraco.
    [string]$PCLento = '',
    # Mostra, por rodada, quantas vezes a partida parou esperando alguém, o atraso dos comandos e o custo de cada quadro.
    [switch]$Medir,
    # Milissegundos que os avisos da sala (quem entrou, quem saiu) demoram; as mensagens entre os jogos chegam antes deles.
    [int]$AtrasoDaSala = 0,
    # "2:3000": da primeira rodada em diante, os avisos da sala chegam à cópia 2 com 3 s a mais de atraso que às outras. Aceita mais
    # de uma, separadas por vírgula.
    [string]$AvisoAtrasado = '',
    [int]$SaiCopia = -1,
    [int]$SaiRodada = 2,
    # -SaiCopia usa SAIR no menu de pausa, em vez de fechar o jogo.
    [switch]$SaiPeloMenu,
    [int]$CaiCopia = -1,
    # Fecha o jogo na sala, entre a primeira partida e a segunda (use com -Partidas 2).
    [int]$SaiDaSala = -1,
    # Segundos, desde que a cena abriu, até -SaiCopia (sem o parâmetro, 5) ou -SaiDaSala (3) sair. Com mais tempo, a saída cai no placar
    # da rodada, ou na sala com todos já prontos.
    [int]$SaiAos = 0,
    # Quem saiu (-SaiCopia ou -SaiDaSala, menos o dono da sala) abre o jogo de novo e volta pelo convite para a segunda partida.
    [switch]$Volta,
    [int]$Empate = 0,
    # Toda rodada dura exatamente estes segundos, com todos vivos até o fim: para medir a rede sem depender da sorte dos robôs.
    [int]$Duracao = 0,
    # Com -Duracao: o time que ganha todas as rodadas, em vez de empatar.
    [int]$Vence = -1,
    [int]$MorteSubita = 0,
    [switch]$Parados,
    [switch]$Tempestade,
    [switch]$Camper,
    [switch]$GravarRaios,
    [switch]$ExpulsaUltimo,
    [int]$Semente = 0,
    [switch]$TrocaHabilidade,
    [int]$SetasDeTime = 0,
    [int]$CopiaSemMod = -1,
    [int]$ControleACada = 0,
    # Modo local: quem usa teclado e mouse (0 = ninguém) e quantas habilidades cada um leva (0 = o que está nas configurações).
    [int]$PessoaDoTeclado = 1,
    [ValidateRange(0, 3)][int]$HabilidadesPorPessoa = 0,
    # Modo jogar: uma pessoa de verdade contra este número de robôs, com som e sem limite de tempo (jogar.cmd abre assim).
    [ValidateRange(1, 7)][int]$Robos = 7,
    # Modo jogar: quem joga é uma pessoa simulada, para conferir o modo sem ninguém.
    [switch]$Conferir,
    # Modo online: cada cópia joga também uma partida local com este número de pessoas antes e outra depois, sem fechar o jogo.
    [int]$LocalAntesEDepois = 0,
    # Cópias com janela, que tiram fotos ("0,2" ou, com tamanho próprio, "0:1280x800,2:1720x720"); as outras rodam sem gráficos.
    [string]$ComJanela = '',
    [int]$Largura = 1280,
    [int]$Altura = 720,
    [int]$TempoMaximo = 240,
    [int]$LimiteParado = 75,
    [int]$Porta = 47600,
    [switch]$SemMod,
    # A partir de quantos jogadores os comandos passam por um central (2 = sempre, 9 = nunca); 0 = o padrão do mod.
    [int]$CentralDe = 0,
    [Parameter(Mandatory)][string]$Pasta,
    [string]$ModDll = '',
    # Cópias com o pacote do Thunderstore ("1,3"), na mesma partida das outras: a DLL sem o atualizador, na pasta em que o gerenciador
    # de mods a põe, e o BepInEx configurado como o de lá.
    [string]$Thunderstore = '',
    [string]$ThunderstoreDll = '',
    [string]$TesteDll = '',
    [string]$Jogo = 'C:\Program Files (x86)\Steam\steamapps\common\Bopl Battle',
    [string]$BepInEx = "$env:APPDATA\Thunderstore Mod Manager\DataFolder\BoplBattle\cache\BepInEx-BepInExPack\5.4.2305\BepInExPack\BepInEx"
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
if (-not $ModDll) { $ModDll = Join-Path $PSScriptRoot '..\..\src\bin\Release\BoplMorePlayers.dll' }
if (-not $ThunderstoreDll) { $ThunderstoreDll = Join-Path $PSScriptRoot '..\..\src\bin\Thunderstore\BoplMorePlayers.dll' }
$doThunderstore = @($Thunderstore -split ',' | Where-Object { $_ -ne '' } | ForEach-Object { [int]$_ })
if (-not $TesteDll) { $TesteDll = Join-Path $PSScriptRoot 'bin\Release\BoplLocalMultiplayer.dll' }
# Outras cópias de teste podem estar rodando (com outra -Porta e outra -Pasta); o jogo de verdade, não.
$jogoAberto = Get-CimInstance Win32_Process -Filter "Name='BoplBattle.exe'" | Where-Object { $_.CommandLine -notmatch 'copia\d+(-volta)?\\BepInEx' }
if ($jogoAberto) {
    throw 'O jogo já está aberto. Feche-o antes de rodar o teste.'
}

# Alguém vai jogar nesta cópia: ela abre como o jogo de verdade, e não como as de teste.
$naMao = $Modo -eq 'jogar' -and -not $Conferir
$quemSaiu = if ($SaiDaSala -ge 0) { $SaiDaSala } else { $SaiCopia }
if ($Volta -and $quemSaiu -le 0) {
    throw '-Volta precisa de um convidado em -SaiCopia ou -SaiDaSala: a Steam simulada só entra na sala de quem a criou.'
}

New-Item -ItemType Directory -Force $Pasta | Out-Null
$Pasta = (Resolve-Path $Pasta).Path
Get-ChildItem $Pasta -File | Remove-Item
$janelas = @{}
foreach ($janela in $ComJanela -split ',' | Where-Object { $_ -ne '' }) {
    $indice, $tamanho = $janela -split ':'
    $janelas[[int]$indice] = if ($tamanho) { $tamanho -split 'x' } else { $Largura, $Altura }
}
$processos = @()

# Ao fechar, a Unity grava o tamanho da janela de teste nas preferências do jogo de verdade. Quem começa primeiro guarda uma
# cópia delas, e quem termina por último a devolve: cada execução deixa um arquivo com o próprio PID enquanto roda.
$chave = 'HKCU\Software\Johan Gronvall\BoplBattle'
$guardadas = "$env:TEMP\bopl-teste-preferencias"
$trava = New-Object Threading.Mutex $false, 'bopl-teste-preferencias'

function Save-Preferencias {
    $trava.WaitOne() | Out-Null
    try {
        New-Item -ItemType Directory -Force $guardadas | Out-Null
        Set-Content "$guardadas\$PID.uso" ''
        if (-not (Test-Path "$guardadas\antes.reg")) {
            cmd /c "reg export `"$chave`" `"$guardadas\antes.reg`" /y >nul 2>&1"
        }
    } finally {
        $trava.ReleaseMutex()
    }
}

function Restore-Preferencias {
    $trava.WaitOne() | Out-Null
    try {
        Remove-Item "$guardadas\$PID.uso"
        $outras = Get-ChildItem "$guardadas\*.uso" | Where-Object { Get-Process -Id $_.BaseName -ErrorAction SilentlyContinue }
        if ($outras -or (Get-Process BoplBattle -ErrorAction SilentlyContinue)) {
            return
        }

        cmd /c "reg import `"$guardadas\antes.reg`" >nul 2>&1"
        $antes = Get-Content -Raw "$guardadas\antes.reg"
        (Get-Item "Registry::$chave").Property | Where-Object { -not $antes.Contains("`"$_`"=") } | ForEach-Object { Remove-ItemProperty "Registry::$chave" -Name $_ }
        Remove-Item -Recurse $guardadas
    } finally {
        $trava.ReleaseMutex()
    }
}

# Uma pasta do BepInEx com o mod recém-instalado.
function Reset-Copia([int]$i, [string]$raiz) {
    New-Item -ItemType Directory -Force "$raiz\plugins", "$raiz\config" | Out-Null
    if (-not (Test-Path "$raiz\core\BepInEx.Preloader.dll")) {
        Copy-Item -Recurse "$BepInEx\core" "$raiz\core"
    }

    if ($doThunderstore -contains $i) {
        # O que vem no pacote de lá, só sem a janela preta do log.
        (Get-Content -Raw "$BepInEx\config\BepInEx.cfg") -replace '(?s)(\[Logging\.Console\].*?\nEnabled = )true', '$1false' | Set-Content -Encoding ascii "$raiz\config\BepInEx.cfg"
    } else {
        @'
[Chainloader]
HideManagerGameObject = true

[Logging.Console]
Enabled = false

[Logging.Disk]
LogLevels = Fatal, Error, Warning, Message, Info
'@ | Set-Content -Encoding ascii "$raiz\config\BepInEx.cfg"
    }

    Remove-Item -Recurse "$raiz\plugins\*", "$raiz\LogOutput.log*", "$raiz\config\com.renanrocha.boplmoreplayers.cfg" -ErrorAction SilentlyContinue
    # Os nomes em português são os da 0.4.0, para poder comparar com ela.
    $procura = $Modo -eq 'atualizar'
    $opcoes = '[General]', "CheckForUpdates = $procura", '[Geral]', "ProcurarAtualizacoes = $procura"
    if ($CentralDe) { $opcoes += '[Network]', "CentralFrom = $CentralDe", '[Rede]', "CentralAPartirDe = $CentralDe" }
    $opcoes | Set-Content -Encoding ascii "$raiz\config\com.renanrocha.boplmoreplayers.cfg"

    Copy-Item $TesteDll "$raiz\plugins\"
    if ($SemMod -or $i -eq $CopiaSemMod) { return }
    if ($doThunderstore -contains $i) {
        New-Item -ItemType Directory -Force "$raiz\plugins\Autor-BoplMorePlayers" | Out-Null
        Copy-Item $ThunderstoreDll "$raiz\plugins\Autor-BoplMorePlayers\"
    } else {
        Copy-Item $ModDll "$raiz\plugins\"
    }
}

# Abre a cópia $i com a própria pasta do BepInEx. Quem volta depois de sair usa outra, para guardar os dois registros. Com
# -Reaberta, é a mesma pasta, do jeito que ficou.
function Start-Copia([int]$i, [switch]$DeVolta, [switch]$Reaberta) {
    $sufixo = if ($DeVolta) { "$i-volta" } else { "$i" }
    $raiz = Join-Path $Pasta "copia$sufixo\BepInEx"
    if (-not $Reaberta) {
        Reset-Copia $i $raiz
    }

    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = "$Jogo\BoplBattle.exe"
    $info.WorkingDirectory = $Jogo
    $info.UseShellExecute = $false
    $argumentos = "--doorstop-enabled true --doorstop-target-assembly `"$raiz\core\BepInEx.Preloader.dll`" -logFile `"$Pasta\unity-$sufixo.log`""
    if ($janelas.ContainsKey($i)) {
        $argumentos += " -screen-fullscreen 0 -screen-width $($janelas[$i][0]) -screen-height $($janelas[$i][1])"
    } elseif (-not $naMao) {
        $argumentos += ' -batchmode -nographics'
    }
    $info.Arguments = $argumentos

    $variaveis = @{
        BMPH_INDEX = $i; BMPH_COUNT = $Copias; BMPH_PORT = $Porta; BMPH_MODE = $Modo; BMPH_OUT = $Pasta
        BMPH_STORM = [int][bool]$Tempestade
        BMPH_CAMPER = [int][bool]$Camper
        BMPH_RECORD_STORM = [int][bool]$GravarRaios
        BMPH_ROUNDS = $Rodadas; BMPH_LEVELS = $Niveis; BMPH_CONDITIONS = $Condicoes; BMPH_DRAW_LEVELS = [int][bool]$Sorteio; BMPH_TEAMS = $Times; BMPH_ABILITIES = $Habilidades; BMPH_PLAYERS = $Jogadores
        BMPH_LATENCY = $Latencia; BMPH_JITTER = $Variacao; BMPH_LOSS = $Perda.ToString([Globalization.CultureInfo]::InvariantCulture); BMPH_LATENCIES = $Latencias; BMPH_JITTERS = $Variacoes; BMPH_HICCUP = $Engasgo; BMPH_OUTAGE = $Queda; BMPH_SLOW = $PCLento; BMPH_MEASURE = [int][bool]$Medir; BMPH_LOBBY_DELAY = $AtrasoDaSala; BMPH_LATE_NOTICE = $AvisoAtrasado
        BMPH_QUIT_INDEX = $SaiCopia; BMPH_QUIT_ROUND = $SaiRodada; BMPH_QUIT_MENU = [int][bool]$SaiPeloMenu; BMPH_LEAVE_AFTER = $SaiAos; BMPH_CRASH_INDEX = $CaiCopia; BMPH_LEAVE_ROOM = $SaiDaSala; BMPH_LEAVER_BACK = [int][bool]$Volta; BMPH_RETURNING = [int][bool]$DeVolta; BMPH_DRAW_ROUND = $Empate; BMPH_ROUND_SECONDS = $Duracao; BMPH_WINNING_TEAM = $Vence; BMPH_SUDDEN_DEATH = $MorteSubita; BMPH_IDLE = [int][bool]$Parados; BMPH_KICK_LAST = [int][bool]$ExpulsaUltimo; BMPH_SEED = $Semente; BMPH_SWAP = [int][bool]$TrocaHabilidade; BMPH_MATCHES = $Partidas; BMPH_OUTSIDER = $CopiaSemMod; BMPH_TEAM_MOVES = $SetasDeTime; BMPH_LATE = $AtrasoUltimo; BMPH_LATE_MEMBERS = $MembrosAtrasados; BMPH_LOBBY_WAIT = $EsperaNaSala; BMPH_GAMEPAD_EVERY = $ControleACada
        BMPH_KEYBOARD_PERSON = $PessoaDoTeclado; BMPH_ABILITY_COUNT = $HabilidadesPorPessoa; BMPH_LOCAL_AROUND = $LocalAntesEDepois; BMPH_UPDATE_ADDRESS = $Endereco
        BMPH_SHOTS = [int]$janelas.ContainsKey($i); BMPH_SCENE_SECONDS = $LimiteParado; BMPH_DESCRIBE_SCENE = [int][bool]$DescreveCena
        BMPH_TWEAKS = $(if ($Retoques) { (Resolve-Path $Retoques).Path } else { '' })
        BMPH_ROBOTS = $Robos; BMPH_CHECK = [int][bool]$Conferir
    }
    foreach ($nome in $variaveis.Keys) {
        $info.EnvironmentVariables[$nome] = [string]$variaveis[$nome]
    }

    $processo = [System.Diagnostics.Process]::Start($info)
    if (-not $naMao) {
        try { $processo.PriorityClass = 'BelowNormal' } catch { }
    }

    $processo
}

# O que o aviso disse e como ficou a pasta do mod.
function Show-Atualizacao([string]$quando) {
    Write-Host "${quando}: $(Get-Content -Raw -Encoding UTF8 "$Pasta\fim-0.txt" -ErrorAction SilentlyContinue)"
    Get-Content -Encoding UTF8 "$Pasta\copia0\BepInEx\LogOutput.log" | Select-String '\[atualizar\]|Loading \[BoplMore|vers[ãa]o|Não consegui|\[Error' | ForEach-Object { "  $($_.Line)" } | Write-Host
    Get-ChildItem "$Pasta\copia0\BepInEx\plugins" | ForEach-Object { "  $($_.Name) $($_.VersionInfo.FileVersion) $((Get-FileHash $_.FullName).Hash.Substring(0, 8))" } | Write-Host
}

Save-Preferencias
try {
    for ($i = 0; $i -lt $Copias; $i++) {
        $processos += Start-Copia $i
    }

    Write-Output $(if ($naMao) { 'O jogo vai abrir. Esta janela fecha junto com ele.' } else { "Cópias abertas: $(($processos | ForEach-Object Id) -join ', ')" })
    $limite = if ($naMao) { [DateTime]::MaxValue } else { (Get-Date).AddSeconds($TempoMaximo) }
    $inicio = Get-Date
    $naoIniciou = $false
    while ((Get-Date) -lt $limite -and ($processos | Where-Object { -not $_.HasExited })) {
        Start-Sleep -Milliseconds 500
        if ($Volta -and $processos.Count -eq $Copias -and $processos[$quemSaiu].HasExited) {
            Move-Item "$Pasta\fim-$quemSaiu.txt" "$Pasta\saida-$quemSaiu.txt"
            $processos += Start-Copia $quemSaiu -DeVolta
        }

        if ($Modo -eq 'atualizar' -and $Endereco -ne 'previa' -and $processos.Count -eq 1 -and $processos[0].HasExited) {
            Show-Atualizacao 'primeira vez'
            $processos += Start-Copia 0 -Reaberta
            $inicio = Get-Date
        }

        # Na mão, espera mais: logo depois de ligar o PC, o jogo abre devagar.
        if (((Get-Date) - $inicio).TotalSeconds -gt $(if ($naMao) { 90 } else { 25 }) -and -not (Select-String -Quiet -SimpleMatch "modo $Modo." "$Pasta\copia0\BepInEx\LogOutput.log")) {
            Write-Output 'O plugin de teste não iniciou na cópia 0; veja unity-0.log.'
            $naoIniciou = $true
            break
        }
    }
} finally {
    # Também roda com Ctrl+C. Só encerra processos que este script abriu.
    foreach ($processo in $processos | Where-Object { -not $_.HasExited }) {
        Write-Host "Encerrando a cópia de PID $($processo.Id), que não terminou sozinha."
        $processo.Kill()
        $processo.WaitForExit()
    }

    Restore-Preferencias
}

if ($Modo -eq 'atualizar') {
    Show-Atualizacao 'reaberto'
    return
}

# Com erro, a janela de jogar.cmd fica aberta, para dar tempo de ler.
if ($naMao) { exit [int]$naoIniciou }

for ($i = 0; $i -lt $Copias; $i++) {
    $fim = Join-Path $Pasta "fim-$i.txt"
    Write-Output "cópia $i -> $(if (Test-Path $fim) { Get-Content $fim -Raw -Encoding UTF8 } else { 'NÃO TERMINOU' })"
}

# O que importa dos logs: times e nascimentos (iguais em todas as cópias), sincronia e erros.
$logs = 0..($Copias - 1) | ForEach-Object { "$Pasta\copia$_\BepInEx\LogOutput.log"; "$Pasta\copia$_-volta\BepInEx\LogOutput.log" } | Where-Object { Test-Path $_ }
$linhas = @($logs | ForEach-Object { Get-Content -Encoding UTF8 $_ })
$linhas | Select-String '\[lobby\] (todos prontos|setas)|\[rodada \d+\]|Partida iniciada como host|\[(sala local|fileira|vaga \d|mouse|placar|sorteio|replay|icones|jogar)\]' | ForEach-Object { $_.Line -replace '^\[[^\]]+\] ', '' } | Group-Object | ForEach-Object { "$($_.Count)x $($_.Name)" }
$sincronia = @($linhas | Select-String 'Sincronia da rodada')
if ($Medir) {
    # Uma linha por cópia e rodada; o custo de cada parte do quadro só da cópia 1, para não repetir.
    for ($i = 0; $i -lt $Copias; $i++) {
        Get-Content -Encoding UTF8 "$Pasta\copia$i\BepInEx\LogOutput.log" | Select-String '\[medida\]|\[jogo\]' | Where-Object { $i -eq 0 -or $_.Line -notmatch '\[jogo\]' } | ForEach-Object { "cópia ${i}: " + ($_.Line -replace '^\[[^\]]+\] ', '') }
    }
}

Write-Output "Sincronia: $(@($sincronia | Where-Object { $_.Line -match 'todas iguais' }).Count) de $($sincronia.Count) pares de cópias com todas as comparações iguais."
Write-Output 'Erros:'
$linhas | Select-String '^\[(Error|Fatal)|^\[Warning.*BoplMorePlayers\]' | Group-Object { $_.Line } | Sort-Object Count -Descending | Select-Object -First 15 | ForEach-Object { "$($_.Count)x $($_.Name)" }
