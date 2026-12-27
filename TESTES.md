# Testes do BoplMorePlayers

São três níveis: testes de unidade, partidas simuladas neste PC e a partida de verdade com os amigos. Só o último usa a
Steam e controles de verdade; os outros dois rodam sozinhos.

---

## 1. Com os amigos

Com 5 pessoas a 0.3.1 já passou, mas travando de vez em quando. Falta ver a 0.4.0 com 5 ou mais, porque a simulação não alcança
a rede da Steam nem a internet de cada um.

1. Mandar para todos a mensagem que está em [AJUDA.md](AJUDA.md). A 0.4.0 é a última que cada um precisa instalar pelo ZIP: as
   seguintes chegam pelo botão ATUALIZAR.
2. Conferir que todos veem o mesmo texto no canto inferior direito do menu: `2.5.1 + BoplMorePlayers` e a mesma versão.
3. Jogar umas 10 rodadas com 5 ou mais pessoas e olhar as linhas `Rede da rodada` do log.

**Esperado:**

- na sala, cada um vê todos os outros, com nome e ping; quem entra começa em uma cor livre, e a seta passa por todas as 8
- o dono da sala clica em COMEÇAR! e todos vão para o mesmo mapa
- o placar fica igual em todas as telas até o fim, e o último time de pé vence
- com 5 ou mais, se a internet de alguém falha, só a tela dessa pessoa para, e ela alcança os outros em seguida
- se alguém fecha o jogo na sala, depois de uma partida, os outros continuam juntos e começam a próxima sem convidar de novo

**No mesmo PC**, a simulação usa controles virtuais. Falta ver mais de 4 controles de verdade ligados juntos: cada pessoa
aperta A e ocupa uma vaga, e cada controle move só o próprio personagem na partida. O jogo registra
`Using Windows.Gaming.Input` no `Player.log`, o caminho do Windows sem o limite de 4 do XInput; o Steam Input pode mudar
isso, e por isso o [AJUDA.md](AJUDA.md) sugere trocar essa opção quando um controle não responde.

**Se algo der errado**, guardar o `BepInEx\LogOutput.log` da pasta do jogo de cada pessoa **antes de abrir o jogo de
novo** (o arquivo é sobrescrito a cada abertura). Para as travadas, basta o de uma pessoa: ele traz o que todos viram. As
linhas que importam:

| Linha no log | Significa |
|---|---|
| `Patches aplicados (...)` para versao, rede, diagnostico, partida, fim da partida, replay, times, sala local, sons, sala e placar | o mod inteiro está ativo |
| `Falha ao aplicar` | aquele grupo ficou como no jogo original; provável atualização do jogo |
| `Sincronia da rodada (seed ...): N comparações com <nome>, todas iguais.` | os dois jogos simularam a mesma partida |
| `DESSINCRONIA com <nome> no frame ...` | as duas simulações se separaram; anotar se o placar ficou diferente |
| `<nome> está no lobby há 20 s sem mandar o olá do mod` | essa pessoa está sem o mod ou com outra versão |
| `Rede da rodada (seed ..., 5 jogadores, central: Ana): 11 s a 60 quadros/s; parou 2 vezes (...); comandos valem em 83 ms; ida e volta 40 ms.` | como foi a rodada nesta tela: quantas vezes o jogo parou esperando comandos e quanto tempo um botão leva para valer |
| `... Falhas na internet do central, que param todos: ...; de cada um, contando essas: Bia 0, Caio 3 (a maior de 130 ms)` | só no log do central: de quem era a internet que falhou |
| `Rede da rodada (seed ..., 4 jogadores, todos com todos): ... Quadros esperando por: Diego 43.` | com até 4 pessoas: por quem esta tela esperou |
| `Rede da rodada na tela de <nome>: ...` | o mesmo resumo, contado por cada um dos outros |
| `O central da próxima rodada será <nome>.` | a internet do central parou todos por 0,1 s ou mais, e outra pessoa vai assumir |
| `O mod está na versão mais nova (0.4.0).` ou `Saiu a versão 0.5.0 do mod; esta é a 0.4.0.` | a consulta ao GitHub funcionou |
| `Versão 0.5.0 instalada; vale quando o jogo abrir de novo.` | a atualização deu certo |
| `Não consegui baixar ... do GitHub: ...` | sem internet, ou o GitHub fora do ar; o jogo segue normalmente |

---

## 2. Partidas simuladas neste PC

`tests/LocalMultiplayer` é um segundo plugin, só de desenvolvimento, que simula a Steam: abre várias cópias do jogo, cada
uma com um "jogador" que aceita o convite, clica em ONLINE, escolhe habilidades, joga e volta para a sala. Não toca na
instalação do jogo nem no perfil do Thunderstore, e nunca vai no ZIP.

```powershell
dotnet build src -c Release -p:BoplProfile=none
dotnet build tests\LocalMultiplayer -c Release
.\tests\LocalMultiplayer\rodar.ps1 -Copias 7 -Rodadas 3 -Pasta C:\Temp\bopl-teste
```

Com `-Modo icones`, uma cópia desenha todas as habilidades em todas as cores de time, com o círculo do próprio jogo, em
`icones-0.png` (as duas últimas colunas, preta e branca, só servem para a medida). O teste reprova se alguma cor do mod
esconder um ícone mais do que o pior caso das 4 cores originais.

Com `-Modo atualizar`, uma cópia abre o menu, clica em ATUALIZAR, fecha e abre de novo; o resumo mostra o que o botão disse e
como ficou a pasta do mod. O `-Endereco` é o repositório no GitHub, ou uma pasta com os mesmos caminhos a partir de `releases/`.
Sem ele, vale o endereço gravado na DLL: é assim que se confere uma versão já publicada.

Com `-Modo local`, uma cópia só faz o papel de todo mundo no mesmo PC: cada pessoa entra com o próprio controle simulado
(uma delas pode usar teclado e mouse), escolhe, joga, volta para a sala, abandona uma partida pelo menu de pausa e sai para
o menu. Em cada passo, o teste confere se as vagas cabem na tela sem se sobrepor e se as novas são iguais à 4ª do jogo.

O jogo de verdade precisa estar fechado. O resumo mostra times, posições de nascimento e placar (cada linha começa com
quantas cópias viram aquilo; tem de ser todas), os pares em sincronia e os erros.

| Para testar | Parâmetros |
|---|---|
| internet ruim de todos | `-Latencia 80 -Variacao 30 -Perda 2` |
| a internet de cada um, em ms e na ordem das cópias | `-Latencias "12,10,15,20,14" -Variacoes "3,2,4,6,5" -Perda 0.5` |
| travadas: mede cada rodada, com um amigo que engasga 120 ms a cada 3 s | `-Copias 5 -Medir -Duracao 30 -Rodadas 1 -Engasgo "4:120:3"` |
| o mesmo com o central engasgando, para ver o papel mudar de mãos | `-Copias 5 -Medir -Duracao 15 -Rodadas 3 -Engasgo "0:120:3"` |
| a internet de alguém cair por uns segundos (aqui, a cópia 3, na rodada 1, depois de 10 s, por 6 s) | `-Queda "3:1:10:6"` |
| um PC fraco | `-PCLento "4:26"` |
| modo central com menos gente, ou desligado | `-CentralDe 2` ou `-CentralDe 9` |
| habilidades e jogadas diferentes | `-Semente 5` |
| troca de habilidade entre rodadas | `-TrocaHabilidade` |
| alguém saindo no meio (0 = dono da sala) | `-SaiCopia 3 -SaiRodada 1` |
| alguém usando SAIR no menu de pausa, e os outros jogando de novo | `-Partidas 2 -SaiCopia 3 -SaiRodada 1 -SaiPeloMenu -AtrasoDaSala 300` |
| alguém fechando o jogo na sala, entre duas partidas (0 = dono da sala) | `-Partidas 2 -SaiDaSala 3` |
| quem fechou o jogo voltando pelo convite para a partida seguinte (só convidados) | os de cima, com `-Partidas 2 -Volta` |
| avisos da sala mais lentos que as mensagens entre os jogos, como na Steam | `-AtrasoDaSala 300` |
| alguém sumindo sem avisar, e o grupo se reunindo em outra sala | `-Partidas 2 -CaiCopia 5 -SaiRodada 1` |
| duas partidas seguidas, com um atrasado | `-Partidas 2 -AtrasoUltimo 40` |
| amigo sem o mod | `-CopiaSemMod 3` |
| Steam demorando a avisar quem entrou na sala | `-MembrosAtrasados 2 -EsperaNaSala 22` |
| expulsar o último que entrou | `-ExpulsaUltimo` |
| todos morrendo juntos | `-Empate 1` |
| morte súbita (o jogo espera 120 s de rodada) | `-MorteSubita 8`; com `-Parados`, ninguém morre antes |
| duplas, e quem ganha | `-Times "0,0,1,1,2"`; com `-Duracao 10 -Vence 1`, o time 1 vence todas |
| a seta passar por todas as cores | `-SetasDeTime 8` |
| controle em vez de teclado | `-ControleACada 2` |
| telas (fotos em `-Pasta`) | `-ComJanela "0,1:1280x800,2:1720x720"` |
| nascimentos em todos os mapas | `-Modo mapas -Copias 7 -Jogadores 8` |
| todas as habilidades com 8 jogadores | `-Modo habilidades -Copias 7 -Rodadas 2 -Jogadores 8` |
| ícones visíveis em todas as cores de time | `-Modo icones -Copias 1 -ComJanela 0` |
| partida no mesmo PC | `-Modo local -Copias 1 -Jogadores 8 -Rodadas 2 -ComJanela 0` |
| só a sala local, com a pessoa 5 no teclado (0 = ninguém) | `-Modo local -Copias 1 -Jogadores 8 -Rodadas 0 -PessoaDoTeclado 5` |
| partida local com menos habilidades por pessoa | `-Modo local -Copias 1 -HabilidadesPorPessoa 1` |
| local, online e local sem fechar o jogo; na última, os amigos saem da sala da Steam durante a partida | `-Copias 3 -Rodadas 1 -LocalAntesEDepois 5` |
| atualização pelo jogo | `-Modo atualizar -Copias 1 -ComJanela 0 -Endereco <repositório>` |
| comparar com o jogo original | `-SemMod` (no modo local, com até 4 jogadores) |
| comparar com outra versão do mod | `-ModDll <caminho da DLL>` |

Dois testes podem rodar ao mesmo tempo com `-Pasta` diferente e `-Porta` distante (cada cópia usa a sua: base, base + 1,
base + 2...). Cada cópia ocupa uns 0,4 GB de memória.

---

## 3. Testes de unidade

Formato dos pacotes, modo central com uma rede de mentira (engasgos, perdas, quedas, troca de central), escolha do time inicial,
fileira de vagas da sala local, atualização da DLL e posições de nascimento em todos os 124 mapas da 2.5.1:

```powershell
dotnet test tests\BoplMorePlayers.Tests -p:BoplProfile=none
```

---

## Publicar uma versão

1. Mudar a constante `Version` em `src/Plugin.cs`. Quem estiver com outra versão não entra na sala: é de propósito,
   porque duas versões diferentes simulariam partidas diferentes.
2. Escrever no [CHANGELOG.md](CHANGELOG.md) o que mudou. A primeira frase aparece no jogo, embaixo do botão ATUALIZAR, e tem no
   máximo 90 letras.
3. Rodar as partidas simuladas; se alguma cor de time mudou, também o `-Modo icones`.
4. Fazer o commit e rodar `.\publicar.ps1`. Ele roda os testes de unidade, monta tudo em `dist\<versão>`, manda o código para o
   GitHub e publica a versão. Se falhar no meio, é só corrigir e rodar de novo: a versão só aparece para os outros no final.

A partir daí, o botão ATUALIZAR aparece para quem abrir o jogo, e o link do ZIP já traz a versão nova. **Saiu com defeito?
Publique uma versão maior com o conserto.** Apagar a ruim não traz de volta quem já atualizou.

**Mudou algo no `Instalar.msi` ou no `Desinstalar.msi`?** Rode só `.\pacote\montar.ps1` e teste em um PC, ou máquina virtual, sem o
mod: `msiexec /i Instalar.msi JOGO="C:\cópia do jogo"`, e o mesmo com o `Desinstalar.msi`. Onde o mod já está instalado, eles
mexem na instalação de verdade, mesmo com o `JOGO=`: para o Windows, é o mesmo programa. São `.msi`, e não `.exe` ou `.bat`,
porque um `.msi` é só uma lista do que pôr ou tirar: quem faz é o próprio Windows, sem rodar nenhum programa nosso.

---

## Registro

| Data | Teste | Build (sufixo) | Resultado | Logs |
|---|---|---|---|---|
| 2026-09-10 | T0 | `p1-50a84048` | **Passou.** 4 patches aplicados; marca de versão aplicada antes de criar o lobby e reaplicada sem duplicar; o mod não saiu do lobby próprio; plugin ativo em todas as cenas. Faltou `Jogo fechando normalmente.` (log em lote do BepInEx), corrigido no build seguinte. | `LogOutput.log` do perfil More Players |
| 2026-09-10 | T0 | `p1-003f3361` | **Passou.** Os 4 grupos (versão, rede, partida, interface) aplicaram, inclusive os transpilers de `CreateFriendLobby` e `Host.Update`; marca de versão ok; plugin ativo em todas as cenas; `Jogo fechando normalmente.` no fim do log; arquivo `com.renanrocha.boplmoreplayers.cfg` criado. | `LogOutput.log` do perfil More Players |
| 2026-09-10 | T2 | `p1-003f3361` | **Passou.** Os jogadores confirmaram placar igual nas duas telas e movimentação normal, sem teleporte. Mesma marca de versão e os 4 grupos de patches nos dois; olá do mod nos dois sentidos; ping de lobby 254/255 funcionando; o StartRequest do mod chegou idêntico (mesma seed, times e cores); jogador local 1 no host e 2 no convidado; 9 rodadas com os mesmos 9 mapas na mesma ordem nas duas máquinas; nenhum erro, desync ou desconexão. Dois problemas só de log: a mensagem de "primeiro ping" usa uma lista só para os dois sentidos, então cada lado registrou apenas um; e o jogador local aparece como número Steam em vez do nome. | `logs/T2-host.log`, `logs/T2-amigo.log` |
| 2026-12-25 | Simulação | DLL antiga (`4686e709`, 0.1.0) | **Não atende ao "todos contra todos".** 5 jogadores: em sincronia, mas times `0, 1, 1, 1, 2` e só 3 dos 4 convidados na tela. 6 jogadores: Beam usado por um jogador 5+ lança exceção e encerra a rodada. | |
| 2026-12-25 | Simulação | `0.2.0` (`283fca8a`, igual à final exceto pelo olá repetido) | **Reprovada** com `-MembrosAtrasados 2 -EsperaNaSala 22`: um olá perdido fazia um amigo com o mod sumir da sala depois de 20 s. Corrigido na `57b093da`. Telas conferidas nesta em 16:9, 16:10, 21:9 e 4:3. | |
| 2026-12-25 | Simulação | `0.2.0` (`57b093da`) | **Passou.** De 5 a 8 jogadores: times sempre diferentes, todos visíveis, todas as comparações de sincronia iguais e nenhum erro do mod. Inclui 80 ± 30 ms com 2% de perda, metade no controle, troca de habilidade, empate geral, morte súbita, duas partidas seguidas com um atrasado, convidado saindo na 1ª rodada, dono saindo, queda sem aviso seguida de sala nova, expulsão, amigo sem o mod, modo de times e Steam demorando a avisar quem entrou. 124 mapas e as 29 habilidades com 8 jogadores, sem erros. | |
| 2026-12-25 | Pacote | `BoplMorePlayers-0.2.0.zip` | **Passou** em cópias do jogo: instalar, reinstalar, desinstalar sem deixar rastro, conviver com outros mods, ZIP não extraído, pasta errada, jogo aberto e pasta sem permissão. O mod carregou e jogou a partir da pasta instalada. | |
| 2026-12-25 | Simulação, no mesmo PC | `0.2.0` (`57b093da`) | **Reprovada.** A 5ª pessoa não conseguia entrar, e a habilidade aleatória saía na mesma ordem toda vez que o jogo era aberto. Corrigidos na 0.3.0; a 0.2.0 não chegou a ser distribuída. | |
| 2026-12-25 | Simulação, no mesmo PC | `0.3.0` (`580f7177`; quase tudo na `533cb501`, que só difere na animação de saída da sala) | **Passou.** De 5 a 8 pessoas: entrar, sair e voltar, listas abertas ao mesmo tempo, partidas completas, 1 a 3 habilidades por pessoa, times repetidos, teclado em vagas diferentes, abandono pelo menu de pausa, 9º controle de fora com a sala cheia. Até 3 pessoas, sala idêntica à do jogo sem o mod. Telas conferidas em 16:9, 16:10, 21:9, 4:3 e 5:4. Sorteio diferente em cada abertura. | |
| 2026-12-25 | Simulação, online | `0.3.0` (as mesmas) | **Reprovada** quando alguém ia embora depois de uma partida online: o grupo se desfazia na sala, e uma partida no mesmo PC fechava se o último amigo saísse da sala da Steam. Os dois casos acontecem também no jogo original (ANALISE 11.5); corrigidos na `bee3a399`. O resto passou: de 5 a 8 jogadores, todas as comparações de sincronia iguais e nenhum erro do mod: duas partidas seguidas, 80 ± 30 ms com 2% de perda, convidado saindo, queda sem aviso, empate geral, amigo sem o mod, e local, online e local sem fechar o jogo. 124 mapas com os mesmos nascimentos da 0.2.0, e todas as habilidades com 8 jogadores, sem erros. | |
| 2026-12-25 | Simulação | `0.3.0` (`bee3a399`, a do ZIP) | **Passou**, com todas as comparações de sincronia iguais e nenhum erro do mod. Quem fecha o jogo na sala (convidado ou dono) ou no meio da partida não desfaz o grupo; um convidado que saiu volta pelo convite para a partida seguinte; SAIR no menu de pausa devolve todos à sala; a partida no mesmo PC continua quando os amigos saem da sala da Steam. Repetidos nesta: 8 jogadores online em duas partidas seguidas, 4 e 8 no mesmo PC, queda sem aviso, amigo sem o mod, expulsão, um atrasado, 80 ± 30 ms com 2% de perda, e local, online e local sem fechar o jogo. | |
| 2026-12-25 | Pacote | `BoplMorePlayers-0.3.0.zip` (com a `bee3a399`) | **Passou** em cópias do jogo: os mesmos casos da 0.2.0 e a instalação por cima dela, que troca só a DLL e mantém a configuração. Uma partida local de 8 jogada a partir da pasta instalada. | |
| 2026-12-26 | Partida de verdade, pela Steam | `0.3.0` (`bee3a399`) | **Passou** com 2 pessoas: duas partidas, 5 rodadas, com a volta à sala entre elas; 201 comparações de sincronia, todas iguais, e nenhum erro nos registros. Quem estava no time amarelo não conseguia identificar algumas habilidades; corrigido na 0.3.1 (ANALISE 12). | `logs/0.3.0-com-amigo.log` |
| 2026-12-26 | Simulação | `0.3.1` (`81cf86a8`, a do ZIP) | **Passou.** Só as cores de dois times e a versão mudaram. Todos os ícones visíveis nos 8 times; no mesmo teste, a 0.3.0 reprova com 4 ícones no amarelo e 3 no turquesa. Regressão com todas as comparações de sincronia iguais e nenhum erro do mod: 8 jogadores online em duas partidas seguidas e com troca de habilidade, 4 e 8 no mesmo PC, quem fecha o jogo no meio da partida ou na sala e volta pelo convite, queda sem aviso, amigo sem o mod, expulsão, um atrasado, duplas, 80 ± 30 ms com 2% de perda, e local, online e local. Com 0.3.0 e 0.3.1 juntas, quem tem versão diferente da sala vê o aviso e não entra, nos dois sentidos. | |
| 2026-12-26 | Pacote, ainda com o `Instalar.bat` | `BoplMorePlayers-0.3.1.zip` (com a `81cf86a8`) | **Passou** em cópias do jogo: os mesmos casos das anteriores e a instalação por cima da 0.3.0, que troca só a DLL. Uma partida local de 8 jogada a partir da pasta instalada. Nenhuma ameaça no Microsoft Defender. | |
| 2026-12-26 | Pacote, sem instalador: só copiar os arquivos | `BoplMorePlayers-0.3.1.zip` (a mesma `81cf86a8`) | **Passou** em cópias do jogo. O ZIP, com a marca de baixado da internet, foi extraído e copiado pelo próprio Explorer, sem nenhum aviso de segurança: a pasta extraída em um jogo limpo, e direto de dentro do ZIP por cima da 0.3.0. Ao atualizar, o Windows só pergunta se substitui os arquivos, e a configuração da pessoa fica. Uma partida local de 8 jogada em cada um. Sem o `winhttp.dll`, o jogo abre original. O BepInEx é idêntico ao do ZIP oficial 5.4.23.5. Nenhuma ameaça no Microsoft Defender; outros antivírus e o Smart App Control ligado não foram testados. | |
| 2026-12-26 | Pacote, com o `Instalar.msi` e o `Desinstalar.msi` | `BoplMorePlayers-0.3.1.zip` (a mesma `81cf86a8`) | **Passou** em cópias do jogo, sem administrador e com os arquivos marcados como baixados. Instalar com dois cliques (1 s): em jogo limpo, por cima da 0.3.0 e de outro `.msi` mantendo a configuração, e de novo para recuperar arquivos perdidos ou estragados. Desinstalar com dois cliques: depois do Instalar, de arquivos copiados à mão ou do `.bat` da 0.3.0, sem deixar sobras na pasta nem registros no Windows. Os dois acham a pasta do jogo pela Steam e, com o jogo aberto, avisam na hora e não mudam nada; se o jogo mudou de pasta, o Instalar manda usar antes o Desinstalar. Uma partida local de 8 jogada a partir do ZIP. O Desinstalar tira o BepInEx mesmo que haja outros mods. Nenhuma ameaça no Microsoft Defender. Não testados: outros antivírus, o Controle Inteligente de Aplicativos ligado e a tela azul do SmartScreen. | |
| 2026-12-26 e 27 | Partida de verdade, pela Steam | `0.3.1` (`81cf86a8`) | **Passou, com travadas.** 144 rodadas com 5 pessoas e 117 com 4, todas em sincronia e sem nenhum erro do mod; habilidades, movimento e nascimentos normais. Com 5, os personagens travavam de vez em quando, e com 4 não (ANALISE 13.1). Quatro vezes alguém ficou 10 s sem responder e a partida se desfez, como no jogo original. Corrigidos na 0.4.0. | `logs/0.3.1-com-5-amigos.log` |
| 2026-12-27 | Simulação | `0.4.0` (`b365945e`; a publicada só tem a mais o endereço do repositório e o número do commit) | **Passou**, com todas as comparações de sincronia iguais e nenhum erro do mod. Com um amigo engasgando, só a tela dele para (ANALISE 13.3). De 3 a 8 jogadores: três rodadas com 8, duas partidas seguidas, um atrasado, central que engasga, sai, some ou fica sem internet, convidado que sai, some, volta pelo convite ou fica 9 s sem internet, PC lento, controles, amigo sem o mod, expulsão, empate geral, 4 contra 4, trios, duplas, a seta por todas as cores, e 8 no mesmo PC. Com 4, igual à 0.3.1. A última bateria **reprovou** um caso, já corrigido nesta: quem vinha de uma partida no mesmo PC entrava na sala online com a cor dela, todos podiam cair no mesmo time e o COMEÇAR! não liberava. Outro caso travava por defeito do simulador, que derrubava a conexão de quem voltava uns 10 s depois de fechar o jogo; corrigido nele. | |
| 2026-12-27 | Atualização pelo jogo | `0.4.0` | **Passou** com um GitHub de mentira: um clique troca a 0.4.0 por uma 0.5.0 de teste, que abre na vez seguinte, sem sobras na pasta. Com o SHA-256 errado, sem a DLL, sem o `versao.txt`, com a mesma versão ou com uma página qualquer no lugar, nada é trocado e o jogo segue normal. Funciona até com o resto do mod quebrado de propósito, e o botão aparece também para quem a sala recusou por ter outra versão. | |
| 2026-12-27 | Pacote | `BoplMorePlayers.zip` da 0.4.0 | **Passou** em pastas de jogo falsas, com instaladores de outra identidade para não mexer no mod deste PC: em jogo limpo, por cima da versão anterior mantendo a configuração, de novo para consertar a DLL, antes e depois de atualizar pelo jogo, e desinstalar sem deixar sobras, também do que foi copiado à mão. A DLL de outro mod fica. Publicação ensaiada do começo ao fim com um GitHub de mentira. | |
| 2026-12-27 | A versão publicada | `0.4.0` | **Passou**, com o GitHub de verdade e sem login. O ZIP do link é idêntico ao gerado. Uma 0.3.9 de teste mostrou o ATUALIZAR, baixou a publicada com um clique e reabriu nela, que diz estar na versão mais nova. Duas rodadas simuladas com 5 jogadores e a DLL tirada do ZIP: todas as comparações de sincronia iguais. | |
| | Mais de 4 controles de verdade no mesmo PC | `0.4.0` | **Falta fazer** (seção 1). | |
| | Com mais de 4 amigos, pela Steam | `0.4.0` | **Falta fazer** (seção 1). | |
