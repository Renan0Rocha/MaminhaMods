# ANALISE — Reconhecimento e desenho do mod

> Mod de até 8 jogadores para Bopl Battle, online e no mesmo PC. As seções 1 a 7 respondem às perguntas do briefing que deu
> origem ao projeto (os números entre parênteses nos títulos são dele), lendo o código decompilado do jogo e o repositório do
> mod antigo, o MoreBopl.
>
> Os links para `decompiled/` só abrem para quem gerar essa pasta: o código é do jogo e não fica no repositório. Com o
> [ilspycmd](https://www.nuget.org/packages/ilspycmd) 11.0.0.9375, na raiz do projeto:
> `ilspycmd -p -o decompiled "<pasta do jogo>\BoplBattle_Data\Managed\Assembly-CSharp.dll"`.
>
> Seções 1 a 7: reconhecimento de 2026-09-10, ainda válido para a 2.5.1 (conferido de novo em 2026-12-25: a DLL
> instalada gera o mesmo código decompilado). Seções 8 e 9: camada de rede, feita em 2026-09-10. Seção 10: a versão
> 0.2.0, todos contra todos com até 8 times, de 2026-12-25. **Seção 11: a versão 0.3.0, até 8 pessoas também no mesmo
> PC**, de 2026-12-25. Seção 12: as cores de time da 0.3.1, de 2026-12-26. **Seção 13: a versão 0.4.0, com menos travadas,
> times livres e atualização pelo jogo**, de 2026-12-27.

---

## 0. Resumo executivo

| Pergunta | Resposta curta |
|---|---|
| **5.2 — Pacote tem tamanho fixo ou variável?** | **Fixo por tipo**, e o jogo identifica o tipo **pelo tamanho** (não existe cabeçalho). Mas o input em partida é **um pacote por jogador**, com o `playerId` num byte. O formato de input na rede **não precisa mudar** para 8 jogadores. O "4 fixo" da rede está concentrado no `StartRequest` (105 bytes, campos `p1..p4`), na montagem do frame (`InputPacketQuad`) e numa colisão de ids 5/6 com ping de lobby. |
| **Lockstep ou state-sync?** | **Lockstep determinístico com atraso de input** (sem rollback), matemática de ponto fixo, seed enviada pelo host e checksum de estado **opcional**. Não existe nenhum pacote de sincronização de estado. |
| **Critérios de abandono (seção 8)** | **Nenhum dispara.** Existe ponto de extensão claro (um único `OnMessage`), e mais jogadores não quebram o determinismo por si só (ver 3.6). |
| **Veredito** | **O projeto continua.** O trabalho de rede é localizado (~15 métodos) e não exige reescrever a camada. |
| **Descoberta extra** | O log do teste real indica que **o MoreBopl foi descarregado logo depois de carregar**. O teste rodou o jogo praticamente vanilla (ver seção 2). |

---

## 1. Ambiente confirmado

| Item | Briefing | Real |
|---|---|---|
| Pasta do jogo | `...\common\Bopl Battle\` | igual |
| Pasta de dados | `Bopl Battle_Data` | **`BoplBattle_Data`** (sem espaço) |
| Versão do jogo | 2.3.3 / 2.4.3 citadas | **2.5.1** (`entered Main menu on patch:2.5.1` no log) |
| Unity | "confirmar" | **2022.3.60** (`UnityPlayer.dll` e log do BepInEx), **Mono** (não existe `GameAssembly.dll`) |
| BepInEx | 5.4.2305 | 5.4.23.5 (é a mesma versão escrita de outro jeito) |
| Biblioteca Steam | "SteamNetworkingSockets" | **Facepunch.Steamworks** (`Facepunch.Steamworks.Win64.dll`), que usa SteamNetworkingSockets por baixo |
| .NET SDK | 8 | **10.0.103** (compila `netstandard2.1` normalmente) |
| ilspycmd | a instalar | instalado, 11.0.0.9375 |
| Perfil TS | `More Players` | existe; `plugins/` está **vazio**; `HideManagerGameObject = false` |

O comando do `ilspycmd` e o `BoplManaged` do csproj no briefing precisam usar `BoplBattle_Data`.

---

## 2. Descoberta: o teste real não testou o mod

Arquivo: `%APPDATA%\Thunderstore Mod Manager\DataFolder\BoplBattle\profiles\More Players\BepInEx\LogOutput.log`,
sessão com `MorePlayers 1.0.0` carregado, gravada em 2026-09-09 23:50. A data no cabeçalho do log
(07/07/2026 21:11:33) é a do executável do jogo, não a da sessão. Era a última sessão registrada no
perfil, então presumo que seja a do teste.

Três evidências independentes:

1. **Assinatura de `UnpatchSelf()`.** Todos os patches aplicam normalmente (linhas 17–273). Logo
   depois de `Chainloader startup complete`, o transpiler de `SteamSocket.OnMessage` roda **de novo**
   (linhas 275–276). No mod, é o único método com prefix **e** transpiler. O `Harmony.UnpatchAll`
   remove um patch por vez e reaplica os que sobram, então remover o prefix faz o transpiler rodar
   outra vez antes de ser removido. O mod chama `harmony.UnpatchSelf()` em `OnDestroy()`
   ([Main.cs:219](referencias/MoreBoplPlayers/Main.cs#L219)). Conclusão: o plugin foi destruído e
   **desfez todos os próprios patches**.
2. **O patch de versão nunca rodou.** `PatchVersion` (prefix em `printText.Awake`) registraria
   `Found version ...`, e essa linha não existe no log, apesar de o menu principal ter carregado.
3. **O lobby continuou limitado a 4.** Contando `new player joined` e `LobbyMemberLeft`, **nunca houve
   mais de 3 conexões remotas ao mesmo tempo** (host + 3). É o comportamento do
   `CreateLobbyAsync(4)` vanilla. Nenhum `starting game!` aparece, ou seja, nenhuma partida começou.

Causa provável: é o problema conhecido do BepInEx em versões novas de Unity, em que o GameObject
`BepInEx_Manager` é destruído ao carregar a primeira cena quando `HideManagerGameObject = false`. O
FixedConfig citado no briefing resolve exatamente isso. O código do jogo não destrói GameObjects soltos,
então a causa não está no jogo.

**Consequências:**
- O que foi observado no teste **não serve de evidência** sobre a compatibilidade do MoreBopl com a 2.5.1.
- Pelo log, os transpilers do MoreBopl **ainda encontram seus alvos na 2.5.1** (nenhum `Failed to patch`).
- O passo 1 da Fase 2 precisa validar também que o plugin **sobrevive** depois do menu principal, não só que ele carrega.
- **Validado em 2026-09-10:** com `HideManagerGameObject = true`, o plugin de teste continuou ativo em todas as cenas
  (menu, seleção online, seleção local, `Level1`, `WinnerTriangle`). Não testei o mesmo plugin com `false`.

Observação sobre o fluxo vanilla: clicar em **JOGAR** online só leva **o próprio jogador** para a cena
`ChSelect_online` ([PlayButton.cs:80](decompiled/PlayButton.cs#L80)). O host não puxa ninguém. Quem leva
todos juntos para o nível é o **START** do host, que só fica disponível quando todos estão prontos e existem
pelo menos dois times diferentes ([CharacterSelectHandler_online.cs:736-767](decompiled/CharacterSelectHandler_online.cs#L736-L767)).

---

## 3. (5.2) Camada de rede — a pergunta que decide o projeto

### 3.1 Topologia

- **Malha P2P completa via relay da Steam.** Todo mundo cria um `SteamSocket` com
  `SteamNetworkingSockets.CreateRelaySocket<SteamSocket>()` ([SteamManager.cs:166](decompiled/SteamManager.cs#L166))
  e abre uma `SteamConnection` para **cada** membro do lobby via `ConnectRelay`
  (`SteamManager.AddMember(Lobby, Friend)`, [SteamManager.cs:349](decompiled/SteamManager.cs#L349)).
  Com 8 jogadores são 7 conexões por máquina.
- **"Host" = dono do lobby Steam.** Ele decide o início da partida, a seed, o nível e as habilidades.
- **Cuidado com o nome:** a classe `Host` ([Host.cs](decompiled/Host.cs)) é o **motor de lockstep que roda
  em todas as máquinas**, não só no host.

### 3.2 Tabela completa de pacotes

| Bytes | Tipo | Quem manda | Encode / Decode (`NetworkTools`) | Assume 4? |
|---:|---|---|---|---|
| 1 | `UICommunicationPacket` (enum `UIPacketType`) | qualquer um | `EncodeUICom` / `ReadUICom` | não |
| 2 | `LobbyInit` | host | `EncodeLobbyInit` / `ReadLobbyInit` | não |
| 3 | `LobbyStateUpdate` (cor, time, pronto) | qualquer um | `EncodeLobbyStateUpdate` / `ReadLobbyStateUpdate` | não |
| 4 | `SimpleLobbyReady` (habilidades) | qualquer um | `EncodeSimpleLobbyReady` / `ReadSimpleLobbyReady` | não |
| 6 | `Ack`: **no jogo** byte0 = playerId 1..4; **no lobby** byte0 = 5 (ping) ou 6 (ack) | qualquer um | `EncodeAckForNetwork` / `ReadAck` | **sim** (colisão, ver 3.7) |
| 14 | `ChecksumPacket` | todos → jogador 1 | `EncodeCheckSum` / `ReadChecksum` | não |
| 15 | `LobbyReadyPacket` | cliente → host → todos | `EncodeLobbyReadyPacket` / `ReadLobbyReadyPacket` | não |
| 67 | `InputPacketUpdate` sem WASD | todos → todos | `EncodeInputForNetwork` / `ReadInputPacketUpdate` | não (1 pacote por jogador) |
| 83 | `InputPacketUpdate` com WASD | todos → todos | idem | não |
| 105 | `StartRequestPacket` | host → todos | `EncodeStartRequest` / `ReadStartRequest` | **sim** (`p1..p4`) |

As constantes de tamanho ficam em [NetworkTools.cs:6-24](decompiled/NetworkTools.cs#L6-L24).

### 3.3 Como os pacotes são despachados

```
SteamSocket.OnMessage(Connection, NetIdentity, IntPtr data, int size, long, long, int channel)
  ├─ descarta se o remetente não está no lobby atual
  ├─ switch (size): 105, 1, 3, 4, 15, 2, 6 → trata e retorna
  └─ senão → Host.ReadPacket(byte[] bytes, int size)
               └─ switch (size): 6 (ack), 67/83 (input), 14 (checksum); o resto é ignorado em silêncio
```

- [SteamSocket.cs:44-269](decompiled/SteamSocket.cs#L44-L269): `public override void OnMessage(Connection connection, NetIdentity identity, IntPtr data, int size, long messageNum, long recvTime, int channel)`
- [Host.cs:375-439](decompiled/Host.cs#L375-L439): `public void ReadPacket(byte[] bytes, int size)`

**Não existe byte de tipo, magic nem versão por pacote.** O tipo é deduzido só pelo tamanho.

### 3.4 Tamanho fixo ou variável?

**Fixo por tipo.** O caso que importa é o `StartRequestPacket`, com buffer fixo de 105 bytes:

```
offset  bytes  campo
0       2      seqNum (ushort, big-endian)
2       4      seed (uint)
6       1      nrOfPlayers
7       1      nrOfAbilites
8       1      currentLevel
9       1      frameBufferSize
10      1      isDemoMask        (bit 0 = host, bits 1.. = connectedPlayers[i])
11      32     p1_id..p4_id      (ulong SteamId ×4)
43      4      p1_color..p4_color
47      4      p1_team..p4_team
51      12     p1..p4 × ability1..3
63      42     zeros (padding que ninguém lê)
```

Com 8 jogadores seriam `11 + 8×13 = 115` bytes, que **não cabem** em 105. Não dá para reaproveitar os
42 bytes de padding para `p5..p8` inteiros (precisaria de 52).

Já o **input durante a partida não assume 4**. Cada jogador manda o próprio
`InputPacketUpdate` (histórico dos últimos 32 frames, com `localPlayerId` no byte 0) para cada conexão.
Um byte comporta ids até 255, então o **formato na rede para 8 jogadores é o mesmo**.

### 3.5 Validação no receptor

- Filtro de remetente: precisa ser membro do lobby atual ([SteamSocket.cs:53](decompiled/SteamSocket.cs#L53)).
  O `StartRequest` só é aceito vindo do dono do lobby ([SteamSocket.cs:61](decompiled/SteamSocket.cs#L61)).
- Pacotes de input, ack e checksum carregam o byte `level` e são descartados se não forem do nível atual.
- **Não há validação de versão por pacote.** A única checagem de versão acontece **ao entrar no lobby**:
  `lobby.GetData("version") == Constants.version` em `SteamManager.JoinLobby(Lobby)`
  ([SteamManager.cs:211](decompiled/SteamManager.cs#L211)). `Constants.version` vem do texto do rótulo de
  versão do menu (`printText.Awake`, [printText.cs:8](decompiled/printText.cs#L8)).
- **Tamanho desconhecido é ignorado em silêncio.** Isso tem dois efeitos:
  1. um cliente vanilla que recebe um `StartRequest` maior simplesmente não inicia a partida, sem erro;
  2. se uma atualização criar um pacote do tamanho X, qualquer pacote de mod com tamanho X passa a ser
     interpretado errado. É **exatamente** a fragilidade que o autor do MoreBopl descreveu.

### 3.6 Lockstep determinístico ou state-sync?

**Lockstep determinístico com atraso de input, sem rollback.**

- **Simulação:** matemática de ponto fixo (`BoplFixedMath.Fix`), avanço por `Updater.TickSimulation(Fix)`
  e RNG inicializado com `Updater.InitSeed(startParameters.seed)`
  ([CharacterSelectHandler_online.cs:219](decompiled/CharacterSelectHandler_online.cs#L219),
  [GameSessionHandler.cs:390](decompiled/GameSessionHandler.cs#L390)).
- **Cada tick** consome **um** `InputPacketQuad` (inputs de p1..p4) da fila `InputBuffer`. Se a fila está
  vazia, a simulação **para e espera**, reenviando o último input, e desconecta quem ficar mudo por mais de
  10 s ([Host.cs:915-966](decompiled/Host.cs#L915-L966)).
- **Handshake de início de nível:** cada máquina manda input com `seq = 0`, e cada par responde com
  `Ack(seq = 0)`. Quando todos os `Client` têm `HasReceivedSyncAck` e `HasSentSyncAck`, `allClientsSynced`
  vira `true` e a fila recebe `delayBufferSize` frames vazios
  ([Client.cs:163-217](decompiled/Client.cs#L163-L217), [Host.cs:601-619](decompiled/Host.cs#L601-L619)).
- **Atraso adaptativo:** `Host.TargetPlayoutDelay(uint)` usa o **pior** lag entre todos os pares, e o
  relógio dos não-hosts se ajusta pelo do jogador 1 ([Host.cs:883-914](decompiled/Host.cs#L883-L914)).
- **Checksum opcional:** se `SteamManager.checkForDesyncs` estiver ligado (campo serializado no prefab;
  **em runtime vale `False`**, ou seja, desligado), cada máquina envia a cada tick um checksum das posições dos `FixTransform` para o
  jogador 1, que compara e encerra a rodada em caso de desync
  ([Host.cs:548-575](decompiled/Host.cs#L548-L575), [Client.cs:278-301](decompiled/Client.cs#L278-L301),
  [Updater.cs:423](decompiled/Updater.cs#L423)).

**Sobre o critério de abandono 2:** a frase "qualquer jogador extra quebra o determinismo" **não se confirma**.
O determinismo depende de todas as máquinas aplicarem **os mesmos inputs na mesma ordem a cada tick**, e o
número de jogadores é só o tamanho desse vetor. A simulação percorre `PlayerHandler.PlayerList()`, que é uma
lista dinâmica. As partes limitadas a 4 no caminho do lockstep são o **struct do frame** e o **passo que
aplica os inputs**. Esse critério vira um **requisito de correção** (todos montam frames idênticos), não um
bloqueio.

### 3.7 Bloqueios concretos de rede para ids 5–8

1. **Colisão do ack com ping de lobby (trava a partida).** `SteamSocket.OnMessage`, `case 6`
   ([SteamSocket.cs:222-263](decompiled/SteamSocket.cs#L222-L263)): se `messageBuffer[0] <= 4`, o pacote é
   ack de jogo e segue para o `Host`. Caso contrário, o byte vira `UIPingType`
   ([UIPingType.cs](decompiled/UIPingType.cs)), com `5 = ping` e `6 = ack`.
   - O ack do **jogador 5** é tratado como ping de lobby e respondido com um pong. O **jogador 6** tem o ack
     consumido como pong. Nos dois casos o pacote **nunca chega ao `Host`**.
   - Resultado: nas outras máquinas, `HasReceivedSyncAck` desses jogadores nunca vira `true`,
     `allClientsSynced` nunca vira `true`, e a rodada **fica travada no primeiro frame**, sem timeout (o
     `return` em [Host.cs:857-866](decompiled/Host.cs#L857-L866) acontece antes da checagem de desconexão).
   - Os valores 5 e 6 do lado de quem envia estão fixos em `SteamConnection.SendPing(float, byte[])`
     ([SteamConnection.cs:104](decompiled/SteamConnection.cs#L104)) e na resposta do `SteamSocket`
     ([SteamSocket.cs:254](decompiled/SteamSocket.cs#L254)).
   - **Isso bloqueia até o escopo mínimo de 5 jogadores.** Os ids 7 e 8 passariam.
2. **`StartRequestPacket` só tem `p1..p4`** (ver 3.4). Quem preenche e quem lê esses campos está listado em 4.3.
3. **Frame de 4 jogadores:** `InputPacketQuad { p1, p2, p3, p4 }` ([InputPacketQuad.cs](decompiled/InputPacketQuad.cs)),
   montado com `switch (PlayerId) case 1..4` ([Host.cs:632-673](decompiled/Host.cs#L632-L673)) e aplicado com
   `GetPlayer(1..4).OverrideInputWithNetworkInput` ([Host.cs:1007-1014](decompiled/Host.cs#L1007-L1014)).
4. **Bug latente em `Host.ReadPacket`:** se o `playerId` do byte 0 não corresponde a nenhum `Client`, `num`
   continua `0` e o pacote é **atribuído a `clients[0]`** (a checagem `num < 0 || num >= Count` nunca dispara,
   [Host.cs:377-393](decompiled/Host.cs#L377-L393)). No vanilla não acontece. Num mod, um id mal mapeado
   contamina o input de outro jogador e causa desync silencioso.

---

## 4. (5.1) Limite de jogadores

### 4.1 Não existe um cap único

`Constants.MAX_PLAYERS = 4` existe ([Constants.cs:19](decompiled/Constants.cs#L19)), mas **só é usado por
`ColorPool`** (seleção local de cor, [ColorPool.cs:82](decompiled/ColorPool.cs#L82)). Os limites reais estão
espalhados em structs de rede, `switch`es por id e arrays serializados de UI.

### 4.2 O array de jogadores é dinâmico

`PlayerHandler.playerList` é `List<Player>` ([PlayerHandler.cs:7](decompiled/PlayerHandler.cs#L7)). Não existe
`new Player[4]`. A simulação, a detecção de vitória (`TeamsLeft`, `NumberOfTeams`), o spawn e a UI de habilidades
entre rodadas (`HandleAbilitySelectUI.Init`) iteram a lista inteira. O que é fixo em 4 são **estruturas
paralelas** à lista (tabela abaixo).

### 4.3 Lista de todos os pontos que assumem ≤ 4

Legenda de prioridade: **P0** bloqueia 5 jogadores online · **P1** quebra algo visível · **P2** cosmético ou fora de escopo.

#### Rede e lockstep

| Pri | Local | Método (assinatura) | O que assume |
|---|---|---|---|
| P0 | [SteamManager.cs:373](decompiled/SteamManager.cs#L373) | `public async Task<bool> CreateFriendLobby()` | `CreateLobbyAsync(4)`: lobby Steam com 4 vagas. A constante fica no `MoveNext` da state machine async. |
| P0 | [SteamSocket.cs:224](decompiled/SteamSocket.cs#L224), [:254](decompiled/SteamSocket.cs#L254) | `public override void OnMessage(Connection, NetIdentity, IntPtr, int, long, long, int)` | `byte0 <= 4` é ack de jogo; 5 e 6 são ping/ack de lobby (colisão, 3.7). Também tem `case 105` fixo. |
| P0 | [SteamConnection.cs:104](decompiled/SteamConnection.cs#L104) | `public void SendPing(float timestamp, byte[] ackPingBuffer)` | Envia o ping com `playerId = 5`. |
| P0 | [StartRequestPacket.cs](decompiled/StartRequestPacket.cs), [NetworkTools.cs:178](decompiled/NetworkTools.cs#L178), [:254](decompiled/NetworkTools.cs#L254) | `ReadStartRequest(byte[], ref byte[], ref byte[], ref byte[])`, `EncodeStartRequest(ref byte[], StartRequestPacket)` | Campos `p1..p4`, 105 bytes. |
| P0 | [SteamManager.cs:688](decompiled/SteamManager.cs#L688) | `public void HostGame(PlayerInit hostPlayer)` | Preenche `p2..p4` a partir de `connectedPlayers[0..2]`. A partir do 5º jogador, os dados são ignorados. |
| P0 | [SteamManager.cs:588](decompiled/SteamManager.cs#L588) | `public void HostNextLevel(Player hostPlayer, NamedSpriteList abilityIcons)` | `switch (Id) case 1..4` para as habilidades da próxima rodada. |
| P0 | [SteamManager.cs:427](decompiled/SteamManager.cs#L427) | `private void InitNetworkClient()` | Mapeia SteamId para `playerId` 1..4 e cria os `Client`. |
| P0 | [SteamManager.cs:1302](decompiled/SteamManager.cs#L1302) | `public static void ForceLoadNextLevel()` | `switch (Id) case 1..4` para aplicar as habilidades. |
| P0 | [CharacterSelectHandler_online.cs:210](decompiled/CharacterSelectHandler_online.cs#L210) | `public static void ForceStartGame(PlayerColors pcs = null)` | Cria os `Player` de `p1..p4` e acha o jogador local entre `p1_id..p4_id`. |
| P0 | [InputPacketQuad.cs](decompiled/InputPacketQuad.cs) | `struct InputPacketQuad` | Frame com 4 inputs. |
| P0 | [Host.cs:588](decompiled/Host.cs#L588) | `private void ProcessNetworkPackets()` | Monta o frame com `switch (PlayerId) case 1..4`. |
| P0 | [Host.cs:781](decompiled/Host.cs#L781) | `private void Update()` | Maior `seqNumber` e `targetDelayBufferSize` entre `p1..p4`; aplica input em `GetPlayer(1..4)`. |
| P1 | [Host.cs:375](decompiled/Host.cs#L375) | `public void ReadPacket(byte[] bytes, int size)` | Id desconhecido cai em `clients[0]` (bug latente, 3.7). |
| P2 | [SteamManager.cs:470](decompiled/SteamManager.cs#L470) | `public void EncodeCurrentStartParameters_forReplay(ref byte[] result, StartRequestPacket p, bool isLocalGame = false)` | Replay com `p1..p4`. |
| P2 | [Host.cs:1061](decompiled/Host.cs#L1061), [:710](decompiled/Host.cs#L710) | `PlayReplayUpdate()`, `GoToNextReplay()` | Replay com `p1..p4`. |
| P2 | [NetworkTools.cs:702-2350](decompiled/NetworkTools.cs#L702) | `SerializeReplay`, `DeSerializeReplay`, `SerializeReplay_compressed`, `ReadCompressedReplay`, `read32InputPacketsForPlayer1..4`, `serialize32InputPacketsForPlayer1..4` | Formato de arquivo `.rep` com 4 jogadores. |

A gravação de replay pode ser desligada com `Host.recordReplay = false` ([Host.cs:36](decompiled/Host.cs#L36)).
MoreBopl e FixedMoreBopl fazem isso.

#### Lobby e seleção online

| Pri | Local | Método / campo | O que assume |
|---|---|---|---|
| P1 | [CharacterSelectHandler_online.cs:13](decompiled/CharacterSelectHandler_online.cs#L13), [:543-566](decompiled/CharacterSelectHandler_online.cs#L543-L566), [:625-631](decompiled/CharacterSelectHandler_online.cs#L625-L631) | `CSBox_online[] networkPlayerBoxes`, `Image[] loadingCircles` (serializados), `private void Update()` | Um quadro por jogador remoto (**3** em runtime). Se faltar quadro, o jogador **não aparece**, mas o START continua funcionando porque as condições de início percorrem `connectedPlayers`. `loadingCircles[m]` é indexado junto com `networkPlayerBoxes[m]`. |
| P1 | [CharacterSelectHandler_online.cs:482](decompiled/CharacterSelectHandler_online.cs#L482), [CSBox_online.cs:66](decompiled/CSBox_online.cs#L66) | `private void Start()`, `public void Init(SteamConnection targetPlayer)` | Escolha automática de time `for (b = 1; b < 4; b++)`. |
| P1 | [SteamManager.cs:226](decompiled/SteamManager.cs#L226), [TeamSelector.cs:84](decompiled/TeamSelector.cs#L84), [:122](decompiled/TeamSelector.cs#L122) | `JoinLobby(Lobby)` → `SetTeamColor(MemberCount - 1)` → `TeamSelector.Select(int)` | O 5º membro recebe o time de índice 4. `teams.teamColors[4]` estoura, porque `TeamColors` tem **4** entradas em runtime (a exceção se repete a cada frame no `Update`). |
| P2 | [CharacterSelectHandler_online.cs:397](decompiled/CharacterSelectHandler_online.cs#L397) | `public static bool IsColorTaken(int playerColor, bool includeLocalChoice = false)` | Cor única por jogador. `PlayerColors` tem **12** cores em runtime, então 8 jogadores cabem sem mudar a regra. |
| P2 | [SteamFrame.cs:23-31](decompiled/SteamFrame.cs#L23-L31), [:164-190](decompiled/SteamFrame.cs#L164-L190) | `squares`, `lookingForPlayersCircles = new Image[3]`, `currentSquareColors = new int[3]`, `HideAllAvatars()`, `ShowAllAvatars()` | 3 avatares remotos. `Hide/ShowAllAvatars` indexam `squares[i]` até `connectedPlayers.Count`, o que estoura com 4 ou mais remotos (só roda ao mudar a opção de esconder informações da Steam). |

#### Gameplay e UI de partida

| Pri | Local | Método / campo | O que assume |
|---|---|---|---|
| P1 | [GameSessionHandler.cs:18](decompiled/GameSessionHandler.cs#L18), [:252-265](decompiled/GameSessionHandler.cs#L252-L265) | `Vec2[] teamSpawns = new Vec2[4]`, `private void SpawnPlayers()` | 4 spawns de time por mapa; ver 5. |
| P1 | [CharacterStatsList.cs:528-616](decompiled/CharacterStatsList.cs#L528-L616) | `private void OnEnable()` | `winnersOfDraw[m]` estoura com 5 ou mais vencedores num empate (**4** slots em runtime; os colegas de time dos vencedores também contam). Time vencedor com 4 membros mostra só 3 (`teams3v1WinnersRef[0..2]`). |
| P2 | [AchievementHandler.cs:80](decompiled/AchievementHandler.cs#L80), [:490-495](decompiled/AchievementHandler.cs#L490-L495) | `killsThisFrame = new int[4]`, `RegisterKill(int)` | Protegido por `1 <= id <= 4`, então não crasha. Jogadores 5–8 só não ganham conquistas de multi-kill. |
| P2 | [GameSessionHandler.cs:560](decompiled/GameSessionHandler.cs#L560) | `DeclareGameUndecided(List<Player>)` | Conquista "empate de 4". Inofensivo. |
| — | [Constants.cs:59-142](decompiled/Constants.cs#L59-L142) | `horizL..selectL`, `GetButton(Button, int)` | Arrays de 4, mas `GetButton` **não é chamado em lugar nenhum** (código morto). |
| P1 | `CharacterSelectBox`, `CharacterSelectHandler` | multiplayer local: 4 vagas, `occupiedRectangles = new bool[5]`, `deviceIds = new int[5]` | Resolvido na 0.3.0 (seção 11). Nenhum código da 2.5.1 usa `ColorPool` (ver 4.1). |

---

## 5. (5.3) Spawn points e times

- **Onde estão os spawns:** `GameSessionHandler.teamSpawns` (`Vec2[4]`), **serializado em cada cena de nível**
  (um `GameSessionHandler` por mapa). Não são globais. `playerSpawns_readonly` só aponta para o array do mapa
  atual ([GameSessionHandler.cs:163](decompiled/GameSessionHandler.cs#L163)). Os valores ficam nos assets das
  cenas, não no código.
- **Como os jogadores são posicionados** (`private void SpawnPlayers()`, [GameSessionHandler.cs:252-265](decompiled/GameSessionHandler.cs#L252-L265)):
  - `num = índice do time` entre os times distintos em jogo, ordenados (0..3).
  - O 1º membro do time nasce em `teamSpawns[num]`.
  - O 2º nasce em `teamSpawns[num] - (spacing, spacing/2)`.
  - **Do 3º em diante, todos nascem no mesmo ponto**, `teamSpawns[num] + (spacing, -spacing/2)`, empilhados.
    Isso é determinístico e não quebra o lockstep, mas fica feio.
  - O contador é `int[] array = new int[4]`, lido com `array[num]` e **também** com `array[list[i].Team]`
    (índice diferente, bug do jogo). Com número de time ≥ 4, dá `IndexOutOfRange`.
- **Por que 4 times:** **spawn e cor ao mesmo tempo.**
  1. Cada mapa tem exatamente 4 `teamSpawns`.
  2. O número de times é `TeamColors.teamColors.Length` ([TeamColors.cs](decompiled/TeamColors.cs)), já que o
     `TeamSelector.Move` cicla por esse tamanho ([TeamSelector.cs:101-107](decompiled/TeamSelector.cs#L101-L107)).
     Em runtime: **4**.
  3. `SpawnPlayers` quebra com time ≥ 4.
- **Implicação para o escopo (até 4 times):** 8 jogadores em até 4 times **já funcionam na lógica de spawn**. A
  única ressalva é o empilhamento do 3º e 4º colega de time (P2, dá para ajustar com um postfix que redistribui
  as posições).
- **Cores de jogador:** `PlayerColors.playerColors` tem **12 cores** em runtime. Mesmo com a exigência de cor única
  (`IsColorTaken`), 8 jogadores cabem sem mudar a regra.

---

## 6. (5.4) Placar

### 6.1 Onde é calculado

- `Player.GamesWon` (setter privado), `Player.Kills`, `Player.Deaths` ([Player.cs:234-238](decompiled/Player.cs#L234-L238)).
- `public void WinAGame()` ([Player.cs:471](decompiled/Player.cs#L471)) incrementa `GamesWon`.
- É chamado **dentro da simulação**, em `GameSessionHandler.UpdateSim(Fix)` ([GameSessionHandler.cs:459-510](decompiled/GameSessionHandler.cs#L459-L510)),
  por `private void WinGame(int team)` e `private void DeclareGameUndecided(List<Player> playerList)`.
- A UI entre rodadas é `CharacterStatsList.OnEnable()` e `HandleAbilitySelectUI`.

### 6.2 Como é sincronizado

**Não é.** Nenhum pacote carrega placar. Cada máquina calcula o placar pela própria simulação determinística.

Entre rodadas, o host escolhe o próximo nível (`GameSession.RandomBagLevel()`, só no host,
[GameSessionHandler.cs:596-599](decompiled/GameSessionHandler.cs#L596-L599)) e reenvia um `StartRequest` com
**seed, nível e habilidades novos** (`HostNextLevel`). Todos então executam `ForceLoadNextLevel`.

Consequência importante:

> **Cada rodada recomeça a simulação sincronizada, mas o placar não é ressincronizado.**
> Se uma rodada diverge, cada máquina registra um vencedor diferente, e o placar fica errado **para sempre**,
> mesmo que as rodadas seguintes pareçam normais. É exatamente o sintoma do MoreBopl
> ("o placar dessincroniza, não sei por quê").

Placar dessincronizado é o **sintoma visível de desync de simulação**. Como o checksum costuma estar
desligado, o desync passa em silêncio.

### 6.3 Causas prováveis no MoreBopl (por leitura de código, não testado)

1. **Fila de inputs nunca limpa (forte).** O mod troca o `Host.InputBuffer` por uma fila **estática** própria,
   `HostPatch.InputBuffer` ([HostPatch.cs:14](referencias/MoreBoplPlayers/HostPatch.cs#L14)), e **nunca a limpa**.
   O vanilla faz `InputBuffer.Clear()` em `Host.Init` ([Host.cs:467](decompiled/Host.cs#L467)), e o prefix do mod
   em `Init` só reseta `previousInputPacket`. Quando o nível troca, cada máquina ainda tem uma quantidade
   **diferente** de frames pendentes, que depende da latência dela. A rodada seguinte começa com inputs
   desalinhados entre as máquinas, e as simulações divergem.
2. **Habilidades por índice em vez de id (médio, só com desconexão).** O `ForceLoadNextLevel` do mod aplica
   `p_ability*[j]` pelo **índice na lista local**, depois de remover desconectados
   ([SteamManagerExtended.cs:114-130](referencias/MoreBoplPlayers/SteamManagerExtended.cs#L114-L130)). O
   `HostNextLevel` escreve `[i + 1]` pela ordem de `connectedPlayers`. Depois que alguém sai, os índices se
   deslocam de forma diferente em cada máquina.
3. **Ids 5 e 6:** o mod mudou só a **comparação** de 5/6 no `OnMessage` (transpiler para 254/255), não o
   **envio** em `SendPing`. Resultado: ping de lobby quebrado (cosmético). Não causa desync.

### 6.4 O que isso sugere para o nosso mod

- Ligar `SteamManager.checkForDesyncs` num modo debug, para que o desync apareça **no tick exato** em vez de
  virar "placar estranho" rodadas depois.
- Opcional: incluir o placar no nosso `StartRequest` estendido, deixando o host como autoridade. Isso **mascara**
  desync, não corrige, então só deve entrar depois de confirmar que não há desync.

---

## 7. (5.5) Comparação com o MoreBopl (`AbstractMelon/MoreBoplPlayers`, commit `30680c1`, 2024-09-04)

> Termos Harmony: **Prefix** roda antes do método original e pode pular o original retornando `false`.
> **Postfix** roda depois. **Transpiler** reescreve as instruções IL (o bytecode .NET) do método. É poderoso,
> mas quebra em silêncio se o compilador do jogo gerar IL diferente. **Reverse patch** copia um método privado
> do jogo para dentro do mod, para poder chamá-lo.

### 7.1 Métodos patcheados: ainda existem na 2.5.1?

| Arquivo do mod | Alvo | Tipo | Existe? | Assinatura igual? | Aplicou na 2.5.1? |
|---|---|---|---|---|---|
| Main.cs | `SteamManager.CreateFriendLobby()` (`MoveNext` da state machine) | Transpiler (4 → MAX) | sim | sim | sim (`Found create lobby instruction`) |
| Main.cs | `printText.Awake()` | Prefix (altera `Constants.version`) | sim | sim | patch aplicado, mas nunca executou (plugin descarregado antes) |
| SteamSocketPatch.cs | `SteamSocket.OnMessage(Connection, NetIdentity, IntPtr, int, long, long, int)` | Prefix + Transpiler (5/6 → 254/255) | sim | sim | sim |
| NetworkToolsExtensions.cs | `NetworkTools.ReadLobbyReadyPacket(byte[], ref byte[])` | Postfix (só log) | sim | sim | sem erro no log |
| SteamManagerExtended.cs | `SteamManager.HostGame(PlayerInit)` | Prefix substituindo o método | sim | sim | sem erro no log |
| SteamManagerExtended.cs | `SteamManager.ForceLoadNextLevel()` | Prefix substituindo; reverse patch de `ChangePlayerAbilites(Player, byte, byte, byte, int, NamedSpriteList)` | sim | sim | sem erro no log |
| SteamManagerExtended.cs | `SteamManager.InitNetworkClient()` | Prefix substituindo | sim | sim | sem erro no log |
| SteamManagerExtended.cs | `SteamManager.HostNextLevel(Player, NamedSpriteList)` | Prefix substituindo | sim | sim | sem erro no log |
| SteamManagerExtended.cs | `SteamManager.KickPlayer(int)` | Prefix (clamp do índice) | sim | sim | sem erro no log |
| CharacterSelecterHandler_online_ForceStartGamePatch.cs | `CharacterSelectHandler_online.ForceStartGame(PlayerColors)`; reverse patch de `InitPlayer(int, byte, byte, byte, byte, byte, int, PlayerColors)` | Prefix substituindo | sim | sim | sem erro no log |
| GameSessionHandlerPatch_LoadNextLevelScene.cs | `GameSessionHandler.LoadNextLevelScene()` | Transpiler (lê seed do pacote do mod) | sim | sim | sim (`Found ... seed`) |
| GameSessionHandlerPatch_LoadNextLevelScene.cs | `GameSessionHandler.SpawnPlayers()` | Prefix (só log) | sim | sim | sem erro no log |
| HostPatch.cs | `Host.Start()` | Transpiler (`nrOfAbilites`) | sim | sim | sim |
| HostPatch.cs | `Host.ReInit()` | Transpiler (`frameBufferSize`) | sim | sim | sim |
| HostPatch.cs | `Host.Init(List<Client>, int, byte, int, bool)` | Prefix | sim | sim | sem erro no log |
| HostPatch.cs | `Host.ProcessNetworkPackets()` | Transpiler (troca a montagem do frame) | sim | sim | sim (encontrou os dois loops) |
| HostPatch.cs | `Host.Update()` | Transpiler (troca fila, atraso adaptativo e aplicação do input) | sim | sim | sim |

Transpilers registram o que encontraram, então dá para confirmar pelo log. Prefix e postfix não registram nada,
e um "sem erro no log" quer dizer que o Harmony não reclamou (se o alvo não existisse, o `PatchAll` lançaria exceção).

**Conclusão:** **nenhum alvo mudou de assinatura** e todos os transpilers encontraram o padrão na 2.5.1. O mod não
morreu por incompatibilidade de versão, e sim por (a) descarregamento do plugin e (b) bugs de lógica e fragilidades.

### 7.2 Fragilidades e lacunas do MoreBopl (o que não repetir)

- **`OnDestroy → harmony.UnpatchSelf()`**: com o `BepInEx_Manager` sendo destruído, desfaz tudo em silêncio.
- **Pacote identificado por tamanho:** o prefix trata **qualquer** pacote com `size >= 24` que não seja 67/83 como
  `StartRequest` ([SteamSocketPatch.cs:57](referencias/MoreBoplPlayers/SteamSocketPatch.cs#L57)). O tamanho é
  `11 + 13·n` (76 com 5 jogadores, 115 com 8), e qualquer pacote novo do jogo com ≥ 24 bytes seria engolido.
- **Fila estática nunca limpa** (6.3, item 1). Causa provável do placar.
- **Transpilers com índices de variável local fixos** (`Ldloc_3`/`Stloc_3` em `HostPatch_ProcessNetworkPackets`).
  Uma recompilação do jogo pode mudar os índices e produzir IL válido, mas errado, sem nenhum erro.
- **Habilidades por índice** e não por id (6.3, item 2).
- **Ping de lobby quebrado:** a comparação foi alterada, mas o envio (`SendPing`, resposta com 6) não.
- **Patch de versão depende da ordem de execução:** `Constants.version` é alterado em `printText.Awake`, mas o lobby
  grava `version` depois do `await` em `CreateFriendLobby`. Funciona por timing, não por garantia.
- **Sem cobertura:** quadros de jogador no lobby (`networkPlayerBoxes`, `SteamFrame.squares`), `SetTeamColor`
  com índice ≥ 4, `winnersOfDraw`, spawns/times (o autor já reconhecia), `Host.ReadPacket` com fallback para `clients[0]`.
- **"Pirated game detector"** em `Update()` que chama `Application.Quit()` quando a Steam não é válida. Não copiar.

---

## 8. Implicações para a Fase 2 (sem código ainda)

Ajustes à "ordem de ataque" do briefing, baseados no que foi encontrado:

0. **Garantir que o plugin sobrevive.** ✅ Validado em 2026-09-10 (ver seção 9).
   - `HideManagerGameObject = true` no `BepInEx.cfg` do perfil (ou instalar o FixedConfig).
   - O plugin vazio deve logar no `Awake`, no `OnDestroy` e depois que o menu principal carrega. O critério de
     sucesso é **não** aparecer o log do `OnDestroy`.
   - **Nunca** chamar `UnpatchSelf()` em `OnDestroy`.
1. **Handshake de versão do mod.** Anexar um identificador do protocolo do mod a `Constants.version`. Assim, só clientes
   com o mesmo mod e o mesmo protocolo entram. Isso é obrigatório: um cliente vanilla não tem como simular 8 jogadores.
   ✅ **Implementado em 2026-09-10; testado com um amigo e com até 8 cópias simuladas** ([TESTES.md](TESTES.md)):
   - postfix em `printText.Awake` acrescenta ` + BoplMorePlayers <versão>` (em build Debug, também os 8 primeiros
     caracteres do MVID do DLL) e corrige o dado `version` do lobby próprio se ele já tiver sido criado sem a marca;
   - postfix em `SteamManager.OnLobbyEnteredCallback` sai de lobbies com versão diferente, porque o `JoinLobby` vanilla
     mostra o erro mas continua membro do lobby Steam (jogador fantasma que bloqueia o START do dono).
2. **Camada de pacotes própria (a "biblioteca" que o autor antigo pediu).**
   - Todo pacote do mod começa com **magic (4 bytes) + versão do protocolo + tipo**.
   - Interceptação num **prefix de `SteamSocket.OnMessage` antes do `switch (size)`**: identificação **pelo
     conteúdo**, não pelo tamanho.
   - Completar com bytes até um tamanho fora do conjunto vanilla `{1, 2, 3, 4, 6, 14, 15, 67, 83, 105}`, para que um
     cliente vanilla que receba um pacote do mod por engano o ignore.
   - Uma atualização do jogo que crie um pacote novo **não colide** com isso.
   ✅ **Implementado em 2026-09-10; testado com um amigo e com até 8 cópias simuladas** ([TESTES.md](TESTES.md)):
   - formato em `src/Network/ModPacket.cs`: magic `BMPK`, protocolo, tipo, tamanho do payload (big-endian) e 0–2 bytes
     de preenchimento; leitura e escrita em `PacketReader`/`PacketWriter`, com testes de unidade em `tests/`;
   - um único prefix em `SteamSocket.OnMessage` (`SteamSocketReceivePatch`) decide primeiro se o pacote é do mod,
     depois se é de 6 bytes, e só então deixa o jogo tratar;
   - primeira mensagem: **olá do mod**, enviada por cada jogo assim que a conexão com outro membro fica pronta
     (postfix em `SteamConnection.OnConnected`) e repetida a cada 3 s (`src/Network/Hello.cs`). Uma só não basta: o jogo
     descarta mensagens de quem a Steam ainda não registrou no lobby, e sem nenhum olá em 20 s o amigo era tratado como
     quem não tem o mod.
3. **`StartRequest` estendido** como um único pacote do mod (`p1..p8`, mapeamento por **playerId**, nunca por
   índice). Os pacotes reliable do Steam chegam em ordem dentro da mesma conexão.
   ✅ **Implementado em 2026-09-10; testado com um amigo e com até 8 cópias simuladas** ([TESTES.md](TESTES.md)):
   - `src/Match/MatchSetup.cs`: dados de até 8 jogadores, com `PlayerId` explícito por slot, sempre ordenados por id;
     formato validado (ids 1..8, sem repetição, no máximo 8) e coberto por testes de unidade;
   - `src/Match/OnlineMatch.cs` substitui, por prefix, `SteamManager.HostGame`, `HostNextLevel`, `InitNetworkClient`,
     `ForceLoadNextLevel` e `CharacterSelectHandler_online.ForceStartGame`, espelhando o código original;
   - `SteamManager.startParameters` continua preenchido (campos comuns e p1..p4), então `LoadNextLevelScene`,
     `Host.Start` e `Host.ReInit` seguem vanilla sem patch;
   - lobby Steam com `MaxPlayers` vagas (config, padrão 8), por transpiler no `MoveNext` de `CreateFriendLobby`;
   - config de debug `FirstGuestPlayerId`: com 5, o convidado de um teste de 2 pessoas vira o jogador 5.
4. **Remapear ping/ack de lobby** (5/6 → 254/255) nos **quatro** lugares: comparação e resposta em
   `SteamSocket.OnMessage` e envio em `SteamConnection.SendPing`. Os ids 5–8 passam a funcionar para ack de jogo sem
   mudar o formato. É barato e desbloqueia o handshake da rodada.
   ✅ **Implementado em 2026-09-10; testado com um amigo e com até 8 cópias simuladas** ([TESTES.md](TESTES.md)):
   - transpiler em `SteamConnection.SendPing` troca só a constante `5` (padrão conferido no IL da 2.5.1: um único
     `ldc.i4.5` antes de `stfld Ack::playerId`);
   - prefix em `SteamSocket.OnMessage` assume **todos** os pacotes de 6 bytes: 254 é ping, 255 é resposta, e qualquer
     outro valor é ack de partida, repassado ao `Host` só se existir um `Client` com aquele id (corrige o
     fallback para `clients[0]` da seção 3.7).
5. **Frame de 8 inputs.** Em `Host.ProcessNetworkPackets` e `Host.Update`, preferir **prefix que substitui o método
   inteiro** a transpiler. O publicizer faz o mod acessar os campos privados em tempo de compilação: se uma
   atualização renomear um campo, **o build quebra** em vez de gerar IL errado. Toda fila ou estado do mod precisa ser
   limpo em `Host.Init`.
   ✅ **Implementado em 2026-09-10; testado com um amigo e com até 8 cópias simuladas** ([TESTES.md](TESTES.md)):
   - `src/Match/InputFrames.cs`: os inputs dos jogadores 5..8 vão numa fila paralela a `Host.InputBuffer`, preenchida
     junto com ela num prefix que substitui `Host.ProcessNetworkPackets` e limpa num postfix de `Host.Init`;
   - `Host.Update` ficou vanilla, exceto por um transpiler com dois pontos conferidos no IL da 2.5.1: o único
     `InputBuffer.Dequeue()` passa a consumir as duas filas, e logo depois de `previousInputQuad = item` os inputs de
     5..8 são aplicados, antes do `try` que chama `Updater.TickSimulation`. Reescrever o método inteiro duplicaria ~260
     linhas de lógica vanilla (espera, reenvio, desconexão, relógio);
   - o maior `targetDelayBufferSize` dos jogadores 5..8 é embutido em p1 no Dequeue, para o atraso adaptativo
     considerá-los (o campo não entra na simulação).
6. **Replay desligado** (`Host.recordReplay = false`), como fazem os dois mods existentes. 🔧 Implementado: desligado
   quando o grupo de patches da partida aplica.
7. **Modo debug com `checkForDesyncs = true`** e log do tick do desync, antes de qualquer teste com 5 ou mais jogadores.
   🔧 **Implementado de outro jeito em 2026-09-10** (`src/Match/DesyncMonitor.cs` e `ChecksumLedger.cs`): em vez de ligar
   a checagem vanilla, que serializa o estado inteiro a cada frame, guarda as amostras sem limite e encerra a rodada ao
   achar diferença, o mod compara `Updater.ComputeChecksum()` entre todas as máquinas **uma vez por segundo**, sempre
   ligado, por um pacote do mod (`StateChecksum`). A primeira diferença de cada jogador por rodada vai para o log com o
   frame e as posições dos jogadores naquele frame; ao trocar de rodada, o log mostra quantas comparações bateram. Não
   amostra com o jogo pausado nem no frame em que um nível carrega. Uma varredura no código decompilado não achou
   `Update`/`LateUpdate`/`FixedUpdate` que escreva posição de `FixTransform`, então alarmes falsos são improváveis, mas
   não impossíveis.
8. **Lobby e UI** (`networkPlayerBoxes`, `SteamFrame`, `SetTeamColor`, `winnersOfDraw`). ✅ Feito na 0.2.0 (seção 10).

Os patches ficam em **grupos** (`Plugin.ApplyPatchGroup`): versao, rede, diagnostico, partida, times, sons, sala e placar, cada um com um Harmony
próprio. Se um patch falhar, o grupo inteiro é desfeito e aquela parte segue vanilla, em vez de ficar metade modificada.
O grupo da partida só é aplicado se o da rede tiver funcionado.
9. **Spawns:** até 4 times já funcionava. Mais de 4 times e o 3º e 4º colegas de time: ✅ feito na 0.2.0 (seção 10).

Protocolo de teste do briefing mantido: **2 jogadores primeiro**. Os itens 0–5 podem ser validados com 2 jogadores
forçando um id alto no convidado: o **host continua com o id 1** (checksum e sincronia de relógio usam o jogador 1
como referência) e o convidado recebe o id 5, e depois o 6. Isso testa a colisão de ack e o frame de 8 sem precisar de 5 contas.

---

## 9. Confirmado em runtime e itens em aberto

Valores serializados em assets e cenas, invisíveis no código decompilado. Medidos em 2026-09-10 pela sonda do
plugin do passo 0 (`src/Diagnostics/RuntimeProbe.cs`), na versão 2.5.1:

| Valor | Resultado | Consequência |
|---|---|---|
| `Constants.version` | `'2.5.1'` | confirma a versão |
| `SteamManager.checkForDesyncs` | `False` | desync passa em silêncio no vanilla |
| `SteamManager.startFrameBuffer` | `8` | atraso inicial de 8 frames |
| `TeamColors.Length` | `4` | `SetTeamColor(4)` estoura com o 5º membro |
| `PlayerColors.Length` | `12` | cor única para 8 jogadores não é problema |
| `CharacterSelectHandler_online.networkPlayerBoxes` / `loadingCircles` | `3` / `3` | só 3 jogadores remotos visíveis no lobby |
| `SteamFrame.squares` / `lookingForPlayersCircles` | `3` / `3` | só 3 avatares remotos |
| `CharacterStatsList.winnersOfDraw` / `teams2v2WinnersRef` / `teams3v1WinnersRef` | `4` / `2` / `3` | empate com 5 ou mais vencedores estoura |
| `Level1` `teamSpawns` | 4 posições distintas: `(-14.38, 8.85)`, `(12.72, 8.66)`, `(-14.62, -1.71)`, `(13.07, -1.42)` | ok |
| `BepInEx_Manager` visível para `GameObject.Find` | `True`, mesmo com `HideManagerGameObject = true` | a detecção de mods do jogo continua funcionando, então o matchmaking público segue bloqueado com mods |

Situação dos itens que tinham ficado em aberto:

- [x] `teamSpawns` dos outros mapas: medidos nos 124 níveis (`tests/BoplMorePlayers.Tests/Dados/niveis-2.5.1.tsv`).
- [x] **Jogador sem o mod no lobby:** ele vê o erro de versão, mas continua membro do lobby Steam até fechar o jogo,
      porque o código dele é vanilla. `src/Network/LobbyMemberFilter.cs` ignora em todas as máquinas quem fica 20 s sem
      mandar o olá do mod (config `IgnoreMembersWithoutMod`). Testado em simulação.
- [x] **Lobby com 5+ jogadores** e **3º/4º colega de time no mesmo ponto:** resolvidos na 0.2.0 (seção 10).
- [x] Linha de encerramento no fim do log: o `DiskLogListener` do BepInEx só grava no disco a cada 2 s (timer) ou no
      `Dispose`, que não roda quando o processo da Unity termina. O que é registrado nos últimos ~2 s antes de fechar
      (ou de um crash) se perde. O plugin força a gravação no `Application.quitting`; confirmado em 2026-09-10.

Fora do código:

- [ ] **Código-fonte do FixedMoreBopl:** não existe em `GeddesWorks/FixedMoreBopl` (404). `GeddesWorks/BoplMoreColors`
      existe. Alternativa: baixar o pacote do Thunderstore e decompilar a DLL para estudo.
- [ ] **Perguntas da seção 9 do briefing (Discord)** continuam valendo, principalmente se já existe lib de pacotes da
      comunidade. Uma resposta positiva mudaria o item 2 da seção 8.
- [ ] Compatibilidade com o FixedMoreBopl (ambos podem patchear `GameSessionHandler`/`CharacterStatsList`).

---

## 10. Versão 0.2.0: todos contra todos com até 8 times (2026-12-25)

### 10.1 Por que a versão anterior não servia

Com 5 cópias simuladas, a partida rodava em sincronia, mas os times saíam `0, 1, 1, 1, 2` (três pessoas juntas) e a sala
mostrava só 3 dos 4 convidados. Com 6 pessoas e a habilidade Beam nos jogadores 5+, uma exceção na simulação encerrava a
rodada em empate.

O limite do jogo é mesmo o de **times (4)**, não o de cores de personagem (12): o número do time indexa direto o asset
`TeamColors`, os 4 `teamSpawns` de cada mapa e um contador `int[4]` em `SpawnPlayers`.

### 10.2 O que mudou

| Limite | Solução | Onde |
|---|---|---|
| 4 cores de time | `TeamColors` ganha 4 cores (hoje vermelho, roxo, grafite e turquesa; seção 12); toda a interface lê do asset | `Match/TeamPalette.cs` |
| 4 nascimentos por mapa | os 4 originais ficam; os novos entram sobre as plataformas, o mais longe possível dos outros | `Match/SpawnPlanner.cs`, `SpawnPlan.cs` |
| time repetido a partir do 5º | cada um entra em um time livre (até a 0.3.1, a seta também pulava os ocupados; seção 13.4) | `Room/InitialTeam.cs`, `Match/Teams.cs` |
| 3 convidados visíveis na sala | 7 caixas em duas fileiras e 7 avatares, com o botão de expulsar | `Room/RemoteBoxes.cs`, `AvatarSquares.cs` |
| sons numerados de 1 a 4 | jogadores 5 a 8 usam os sons de 1 a 4 (era o que derrubava o Beam) | `Patches/SoundPatches.cs` |
| tela entre rodadas | a fileira de habilidades encolhe para caber; 4 rostos no empate, e todos os vencedores com coroa embaixo | `Patches/InterfacePatches.cs` |

### 10.3 Decisões

- **Um time por pessoa foi a regra online até a 0.3.1**, com a opção `TodosContraTodos` para desligá-la. A 0.4.0 voltou à do
  jogo original (seção 13.4).
- **Nascimentos são parte da simulação.** Só `Fix` e ordem fixa, nada de `float` ou sorteio; senão cada máquina poria os
  jogadores em um lugar. Plataformas que andam sozinhas só valem se o próprio mapa já nasce alguém nelas: nas outras, quem
  ficasse parado morria antes de reagir.
- **A versão inteira entra no texto comparado pela sala** (`2.5.1 + BoplMorePlayers 0.2.0`), não só a do protocolo: duas
  builds com regras de nascimento diferentes dessincronizariam. O mesmo texto aparece no menu, para conferir de olho.

### 10.4 Observado na simulação

- Em 4 dos 124 mapas (e 12, e 17, espace 1 e espace 7), quem fica parado morre esmagado nos primeiros 8 s. No jogo
  original com 4 jogadores acontece igual.
- Se o dono da sala sai no meio da partida, o jogo registra um `NullReferenceException` em
  `CharacterSelectHandler_online.OnLobbyInit`. É do jogo original (reproduzido sem o mod): outra pessoa vira dona e a partida
  continua. Corrigido na 0.4.0 (seção 13.6).
- O mesmo `NullReferenceException` aparece em quem aceita um convite no menu depois de uma partida, também sem efeito.
- Se alguém some sem avisar, o jogo espera 10 s e devolve todos ao menu (`Host.Update`, `LeaveGame(abandonLobbyEntirely: true)`).
  Acontece no jogo original: foi assim que terminou a sessão de 23/12/2026 gravada no `Player.log` deste PC. Com o mod, o
  grupo se reúne em outra sala e joga normalmente.
- A morte súbita (aos 120 s) encerra a rodada também com 8 jogadores.
- **Não alcançado pela simulação:** a rede da Steam de verdade, com a internet de cada um.

---

## 11. Versão 0.3.0: até 8 pessoas no mesmo PC e sorteio corrigido (2026-12-25)

### 11.1 O sorteio repetido

Na 0.2.0, partidas no mesmo PC sorteavam a habilidade aleatória sempre na mesma ordem depois de abrir o jogo. A causa era
do mod: [Updater.cs:224](decompiled/Updater.cs#L224) só troca a seed de uma partida local quando `Host.recordReplay` está
ligado, e a 0.2.0 o desligava para o jogo não salvar um replay com mais de 4 jogadores. Online não acontecia, porque a seed
vem do host.

Agora `recordReplay` fica como no original, e o mod esvazia a gravação em `Host.SaveReplay` quando a partida não cabe no
formato (online com o mod, ou mais de 4 pessoas). Partidas locais de até 4 voltaram a gravar replay. Conferido pelo estado
do gerador antes do primeiro sorteio: na 0.2.0, `08A94908` em toda abertura; na 0.3.0, um valor diferente em cada uma.

### 11.2 A sala local com 8 vagas

| Limite | Solução | Onde |
|---|---|---|
| 4 vagas (`characterSelectBoxes`) e dois arrays estáticos de 5 | 4 cópias da 4ª vaga, e arrays de 9: como no original, uma posição a mais do que vagas | `Room/LocalBoxes.cs` |
| 4 colunas já ocupam a tela | a fileira cresce uma vaga por vez e só encolhe quando não cabe | `Room/LocalBoxRow.cs` |
| painéis escondidos a uma distância fixa, na escala da vaga | com a vaga menor, a distância aumenta na mesma proporção; senão as listas fechadas apareciam no alto da tela | `Room/OffScreenPanel.cs` |
| replay com 4 jogadores | gravação esvaziada (11.1) | `Patches/ReplayPatches.cs` |
| fila do placar sobre "SELECIONAR HABILIDADES" | com 5 a 8, a fila termina no mesmo ponto em que termina com 4 no original | `Patches/InterfacePatches.cs` |

A partida em si já aceitava 8 pessoas desde a 0.2.0 (times, nascimentos, sons e placar são os mesmos do online).

### 11.3 Decisões

- **A cópia parte do estado do arquivo da cena.** Quando `CharacterSelectHandler.Start` roda, a 4ª vaga já passou pelo
  `Awake`: painéis fora da tela, textos traduzidos, lista de habilidades montada. A cópia nasce dentro de um objeto inativo,
  tem isso desfeito e só então é ativada, para o `Awake` do próprio jogo preparar tudo de novo.
- **Até 3 pessoas, nada muda.** Posição, tamanho e texto de cada elemento das 4 vagas são idênticos aos do jogo sem o mod.
  Da 4ª pessoa em diante há sempre uma vaga livre à vista, porque é clicando nela que entra quem usa teclado e mouse.
- **Quem está em uma vaga não muda de vaga** quando outra pessoa sai: a fileira só diminui até a última ocupada.
- **Times repetidos continuam permitidos no mesmo PC**, como no original. As vagas começam em 8 times diferentes; quem quer
  jogar em dupla escolhe a mesma cor. Desde a 0.4.0, as salas online são iguais.
- `Protocol.Version` continua 2, porque nenhum pacote mudou. O texto da versão mudou, então 0.2.0 e 0.3.0 não se encontram.

### 11.4 Observado na simulação

- Comportamentos do jogo original, iguais sem o mod: na volta de uma partida, o painel ENTRAR fica parado atrás da coluna de
  quem já está na vaga; em telas 5:4, a borda da lista de habilidades aparece no alto da sala; em português, o "S" de
  "SELECIONAR HABILIDADES" fica atrás do primeiro círculo do placar.
- Abandonar uma partida pelo menu de pausa mantém todos na sala local, com as escolhas, também com 8 pessoas.
- Local, online e local de novo, sem fechar o jogo: sem erros e com as partidas online em sincronia, depois da correção
  da 11.5.
- **Não alcançado pela simulação:** mais de 4 controles de verdade. O jogo usa o `Windows.Gaming.Input` (está no
  `Player.log`), que, segundo a [equipe da Unity](https://discussions.unity.com/t/unity-wont-detect-more-than-4-controllers-for-local-multiplayer-using-new-input-system/923743),
  deve aceitar mais controles ao mesmo tempo, sem o limite de 4 do XInput.

### 11.5 Quem vai embora depois de uma partida online

Defeito do jogo original, reproduzido sem o mod. Na volta normal para a sala,
[`ForceBacktoAbilitySelect`](decompiled/SteamManager.cs#L1281) não limpa a lista de conexões da partida (`Host.clients`), ao
contrário de `ForceBacktoAbilitySelect_instant` e de `LeaveGame`. [`Host.Update`](decompiled/Host.cs#L781) continua
comparando essa lista com quem está na sala da Steam e, quando um daqueles amigos sai, trata como queda no meio da partida:

- **na sala online**, cada jogo que ficou chama `LeaveGame(abandonLobbyEntirely: true)`: sai da sala e cria outra, só dele.
  O grupo se desfaz sem aviso, com os outros ainda desenhados na tela, e o COMEÇAR! nunca libera;
- **numa partida no mesmo PC**, com o grupo ainda na mesma sala da Steam, a partida fecha e volta para o menu quando o
  último amigo sai.

O mod limpa a lista quando a sala online abre (`ForgetFinishedMatchPatch`). Ela só serve durante a partida, e a seguinte
monta outra. Sair no meio da partida continua como no original: quem fecha o jogo some, e os outros seguem jogando; quem
usa SAIR no menu de pausa encerra a partida e devolve todos à sala. Quem saiu pode voltar pelo convite quando o grupo estiver
na sala; durante a partida, a sala não aceita ninguém (`SetJoinable(false)`).

O defeito apareceu como uma falha rara no teste "local, online e local": as três cópias abandonavam a partida local quase
juntas, e só a última a sair podia sentir. Hoje a cópia 0 espera as outras saírem da sala antes de abandonar a dela, e o
teste falha sempre que a partida fecha sozinha.

---

## 12. Versão 0.3.1: cores de time que escondiam habilidades (2026-12-26)

Na primeira partida pela Steam de verdade, quem estava no time amarelo não conseguia identificar algumas habilidades. A cor
do time é o fundo do círculo que fica sobre o personagem (`AbilityReadyIndicator.SetColor`), e o ícone vai por cima, sem
contorno. O sinal de menos do raio de encolhimento é `#FFC221`; o amarelo da 0.3.0 era `#F2C72E`.

`rodar.ps1 -Modo icones` desenha os 30 ícones (29 habilidades e a aleatória) em cada cor de time, com o prefab e o shader do
jogo, e mede a distância média (OKLab × 100) entre os pixels do ícone e o fundo. A régua é o pior caso das 4 cores
originais: **9,5**, a pistola magnética no laranja.

| Time | 0.3.0 | Abaixo da régua | 0.3.1 | Menor nota |
|---|---|---|---|---|
| 5º | amarelo `#F2C72E` | raio de encolhimento 1,4; invisibilidade 5,7; pedra 7,8; meteoro 9,4 | vermelho `#A81036` | 13,9 (pistola magnética) |
| 6º | roxo `#6B4FD8` | nenhuma | igual | 22,8 (gancho) |
| 7º | grafite `#565D6B` | nenhuma | igual | 11,8 (gancho) |
| 8º | turquesa `#3FD9C6` | teleporte 7,3; duplicador 7,3; arma de desaparecimento 7,4 | turquesa mais escuro `#1ABCB8` | 12,2 (duplicador) |

- **Cor clara não serve de fundo.** As 4 originais têm brilho médio, e metade dos ícones é amarela, branca ou ciano. Um
  amarelo escuro vira oliva, perto demais do verde. Com todos os ícones visíveis, as cores mais distantes dos outros times
  foram lilás e vermelho-escuro; como já há um rosa e um roxo, ficou o vermelho.
- **O turquesa só escureceu o necessário.** Quanto mais escuro, melhor para os ícones e mais perto do verde e do azul: a
  distância até o time mais parecido caiu de 19,4 para 14,4 (laranja e rosa, o par original mais próximo, têm 17,0).
- Com a habilidade recarregando, o jogo desbota o círculo inteiro. Medido contra o fundo desbotado, as cores novas também
  ficam acima do pior caso das originais, e as antigas não ficavam.
- Só a aparência mudou (`Protocol.Version` continua 2), mas a versão nova também não entra em sala da 0.3.0: o grupo veria
  cores diferentes para o mesmo time.

---

## 13. Versão 0.4.0: menos travadas, times livres e atualização pelo jogo (2026-12-27)

### 13.1 Por que travava com 5

Na noite de 26 para 27/12, um grupo jogou a 0.3.1 pela Steam: 144 rodadas com 5 pessoas e 117 com 4, todas em sincronia e sem
nenhum erro do mod. Com 5, porém, os personagens travavam de vez em quando; voltando para 4, parava.

Não é falta de FPS. É a regra do jogo original: cada um manda os comandos direto a cada um dos outros, e a simulação só dá um
passo quando chegaram os de **todos** ([Host.cs:601-619](decompiled/Host.cs#L601-L619)). Um engasgo de 120 ms na internet de uma
pessoa para a tela de todas. Com 4 pessoas são 12 caminhos que não podem falhar; com 5, são 20; com 8, 56. E a pessoa a mais traz
a própria internet: se for a pior do grupo, todos passam a sentir.

A conversa entre os jogos já passa pelos servidores da Steam (seção 3.1). Uma VPN, um proxy ou um servidor nosso mudariam o
caminho, mas não a espera por todos.

O jogo não registra as paradas, então não dá para saber quantas houve naquela noite. A 0.4.0 registra (seção 13.3).

### 13.2 O modo central

Com 5 ou mais pessoas, uma delas é o **central**: junta os comandos de todos e devolve os quadros prontos. Cada um passa a
depender só da própria internet e da do central. Com 4 ou menos, nada muda em relação ao original. A opção
`[Rede] CentralAPartirDe` (5; 9 desliga) vale para a sala inteira e é a de quem criou a sala.

| Situação | O que acontece | Onde |
|---|---|---|
| o comando de alguém não chegou a tempo | o central repete o último e segue; depois de 0,25 s sem notícia, o personagem para de andar, para não cair do mapa; um toque de botão que chega até 0,6 s atrasado ainda vale | `Central/CommandLane.cs` |
| alguém ficou para trás | recebe os quadros que perdeu e joga mais rápido até alcançar os outros | `CentralRound.cs`, `FrameLog.cs`, `PlayoutPace.cs` |
| os quadros não chegam em intervalos regulares | cada jogo mantém a menor folga que evita paradas, e aprende de uma rodada para a outra | `PlayoutPace.cs` |
| o central não ouve ninguém por 0,5 s | para e espera: quem está sem internet é ele | `CentralRound.cs` |
| o central sai do jogo | o jogador de menor número continua a partir do quadro mais novo que alguém tiver | `CentralRound.cs` |
| o central some sem avisar | depois de 8 s, se os outros confirmam que também não o ouvem, idem | `CentralRound.cs` |
| alguém some por 10 s | sai sozinho, com um aviso no menu, e os outros continuam; no original, todos voltam ao menu | `CentralMode.cs` |
| a internet do central parou todos por 0,1 s ou mais na rodada | ele indica o convidado mais estável, entre os que estão perto, para ser o central da próxima | `CentralRound.NextHub` |

Na primeira rodada, o central é o dono da sala. Todos simulam os mesmos quadros, então o placar continua igual em todas as telas.

### 13.3 O que se ganha e o que se paga

Medido com o jogo de verdade e a Steam simulada: 5 jogadores, 30 s, e um deles com engasgos de 120 ms a cada 3 s, mais ou menos:

| | 0.3.1 | 0.4.0 |
|---|---|---|
| quem tem a internet ruim | 13 paradas, 967 ms ao todo | 13 paradas, 934 ms ao todo |
| cada um dos outros | 12 ou 13 paradas, 834 a 934 ms ao todo | 0 a 2 paradas, até 33 ms ao todo |
| do toque no botão até ele valer | 85 a 87 ms | 66 ms no central; 83 a 128 ms nos outros |

- **O preço é o caminho mais longo.** O comando de um convidado passa pelo central antes de chegar aos outros, e por isso o
  central é quase sempre alguém perto. O do próprio central espera até 4 passos (66 ms) para ele não levar vantagem demais.
- **Se a internet ruim é a do central, ela ainda para todos**, como no original, mas só naquela rodada: com o papel passado
  adiante, na seguinte só para quem tem o problema.
- **O que cada um viveu fica no log.** No fim da rodada, cada jogo conta aos outros quantas vezes parou, por quanto tempo e em
  quanto tempo os comandos valeram ("Rede da rodada", no [TESTES.md](TESTES.md)).
- Falta medir com a Steam e a internet de verdade.

### 13.4 Times

A regra voltou a ser a do jogo original: a seta passa por todas as cores, também pelas que já têm gente, e quem está na mesma cor é
um time só. Continuam as 8 cores, então ainda dá para jogar todos contra todos, ou em qualquer divisão. O COMEÇAR! só libera com
pelo menos dois times prontos, também como no original.

- **Quem entra começa em uma cor livre.** O original procura só entre 3 times e, sem achar, deixa a pessoa no do dono da sala.
- **Uma cor repetida logo na chegada é coincidência.** Dois podem entrar juntos, antes de saber a cor um do outro. Por 5 s, quem
  ainda não mexeu na seta troca para outra livre; depois disso, ou depois de mexer, ninguém tira ninguém do lugar. Na volta de
  uma partida online, cada um continua na cor em que estava.
- A opção `TodosContraTodos` não existe mais. A linha que sobrou no arquivo de configuração de cada um não faz nada.
- Quando um time de 4 ou mais vence, a tela final mostra 3 rostos grandes, que é o que cabe, mas todos ganham o ponto e a coroa.

### 13.5 Atualização pelo jogo

Ao chegar ao menu, o mod lê `releases/latest/download/versao.txt` do repositório no GitHub: versão, SHA-256 da DLL e uma frase
com as novidades. Se for mais nova, aparece o botão ATUALIZAR. O clique baixa a DLL, confere o SHA-256 e a troca pela instalada;
vale quando o jogo abrir de novo. Se algo falhar, o botão passa a abrir o ZIP no navegador.

- **Nada é baixado nem trocado sem o clique**, e `[Geral] ProcurarAtualizacoes = false` desliga até a consulta.
- **O Windows não deixa sobrescrever uma DLL em uso, mas deixa renomear.** A nova é gravada ao lado, a atual vira `.antiga`, e a
  nova assume o nome. Se a troca parar no meio, a atual volta. As sobras são apagadas na abertura seguinte (`Updates/ModFile.cs`).
- **O atualizador não usa nenhuma classe do jogo** e começa antes do resto do mod. Se uma atualização do Bopl Battle quebrar o
  mod, ainda dá para receber o conserto pelo botão.
- **`releases/latest/download` é um endereço comum**, e não a API do GitHub, que
  [limita as consultas sem conta](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api) a 60 por hora
  em cada internet.
- **A confiança é na conta do GitHub.** O SHA-256 vem do mesmo lugar que a DLL: pega um arquivo cortado ou trocado no caminho,
  mas não quem tiver a senha da conta. Por isso ela merece verificação em duas etapas.
- **Uma versão com defeito não se apaga: publica-se uma maior.** Quem já atualizou não volta para uma anterior, porque o mod só
  oferece versões mais novas do que a instalada.

### 13.6 Outras mudanças

- `Protocol.Version` passou a 3: há mensagens novas, e a configuração da partida diz quem é o central.
- Quando o dono da sala saía no meio da partida, o `NullReferenceException` da seção 10.4 descartava também as mensagens que
  tinham chegado junto. Corrigido em `LobbyInitDuringMatchPatch`.
- A DLL não leva mais o caminho da pasta de quem compilou, e sai idêntica de qualquer pasta (`PathMap`).
