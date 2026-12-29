using System;
using System.Globalization;

namespace BoplLocalMultiplayer
{
    // Tudo vem de variáveis de ambiente (rodar.ps1). Sem BMPH_INDEX, o plugin não faz nada.
    internal static class TestSettings
    {
        public static readonly int Index = Int("BMPH_INDEX", -1);
        public static readonly int Count = Int("BMPH_COUNT", 1);
        public static readonly int Port = Int("BMPH_PORT", 47600);

        // "online": lobby, convite e partida completa. "mapas": carrega os níveis um a um e confere os nascimentos.
        // "habilidades": uma rodada acelerada por habilidade, sem rede. "local": todos na mesma cópia, sem rede.
        // "atualizar": o aviso de versão nova, do clique até o jogo reaberto. "jogar": uma pessoa de verdade contra robôs (HandMatch).
        public static readonly string Mode = Text("BMPH_MODE", "online");
        public static readonly string OutputDir = Text("BMPH_OUT", ".");

        // Modo jogar: quantos robôs, e se quem joga é uma pessoa simulada, para conferir o modo sem ninguém (HandMatchCheck).
        public static readonly int Robots = Int("BMPH_ROBOTS", 7);
        public static readonly bool ChecksHandMatch = Int("BMPH_CHECK", 0) == 1;
        public static bool PersonPlays => Mode == "jogar" && !ChecksHandMatch;

        // Só quem joga ouve o jogo; com BMPH_MUTE=1 no terminal que abre o jogar.cmd, nem ele, para conferir a abertura sem barulho.
        public static bool IsMuted => !PersonPlays || Int("BMPH_MUTE", 0) == 1;

        // Modo atualizar: onde procurar versões, no lugar do repositório do mod.
        public static readonly string UpdateAddress = Text("BMPH_UPDATE_ADDRESS", "");
        public static readonly int Rounds = Int("BMPH_ROUNDS", 3);
        public static readonly int[] Levels = IntList("BMPH_LEVELS");

        // Modo online: em vez de abrir Levels em ordem, deixa só eles na sacola do jogo, e é o sorteio dele que escolhe.
        public static readonly bool DrawsLevels = Int("BMPH_DRAW_LEVELS", 0) == 1;

        // As condições de mapa, uma por rodada e em ordem (0 = nenhuma, 1 = gravidade baixa, 2 = meteoros, 3 = água subindo). Vazio: nenhuma,
        // para um teste não mudar de uma vez para a outra. -1: o sorteio do mod.
        public static readonly int[] Conditions = IntList("BMPH_CONDITIONS");
        public static readonly int LatencyMs = Int("BMPH_LATENCY", 0);
        public static readonly int JitterMs = Int("BMPH_JITTER", 0);
        public static readonly double LossPercent = Number("BMPH_LOSS", 0);

        // Internet de cada jogador, em ms, na ordem das cópias: o caminho entre dois soma o de um com o do outro.
        public static readonly int[] Latencies = IntList("BMPH_LATENCIES");
        public static readonly int[] Jitters = IntList("BMPH_JITTERS");

        // "cópia:ms:segundos": a internet dessa cópia engasga por tantos ms, em média uma vez a cada tantos segundos.
        private static readonly int[] hiccup = ForThisCopy("BMPH_HICCUP");
        public static readonly int HiccupMs = hiccup.Length > 0 ? hiccup[0] : 0;
        public static readonly int HiccupEverySeconds = hiccup.Length > 1 ? hiccup[1] : 5;

        // "cópia:rodada:segundos:duração": nessa rodada, depois de tantos segundos, a internet da cópia cai, e volta depois da duração.
        private static readonly int[] outage = ForThisCopy("BMPH_OUTAGE");
        public static readonly int OutageRound = outage.Length > 0 ? outage[0] : 0;
        public static readonly int OutageAfterSeconds = outage.Length > 1 ? outage[1] : 0;
        public static readonly int OutageSeconds = outage.Length > 2 ? outage[2] : 0;

        // "cópia:ms": cada quadro dessa cópia gasta tantos ms a mais de processador, como em um PC fraco.
        private static readonly int[] slow = ForThisCopy("BMPH_SLOW");
        public static readonly int SlowFrameMs = slow.Length > 0 ? slow[0] : 0;

        // Mede travamentos, atraso, custo por quadro e lixo de memória de cada rodada (Perf).
        public static readonly bool Measure = Int("BMPH_MEASURE", 0) == 1;

        // "cópia:ms": da primeira rodada em diante, os avisos da sala chegam a essa cópia tantos ms depois do que chegariam. É o que
        // acontece quando alguém só fica sabendo que o dono da sala mudou depois de o novo já ter mandado começar a próxima rodada.
        // Antes disso não: a cópia nem conseguiria entrar na sala.
        private static readonly int[] lateNotice = ForThisCopy("BMPH_LATE_NOTICE");
        public static readonly int LateNoticeMs = lateNotice.Length > 0 ? lateNotice[0] : 0;

        // Atraso dos avisos da sala (quem entrou, quem saiu), que na Steam passam pelos servidores dela: com ele, as mensagens
        // que os jogos trocam direto chegam antes, como a de quem sai pelo menu de pausa.
        private static readonly int lobbyDelay = Int("BMPH_LOBBY_DELAY", 0);
        public static int LobbyDelayMs => lobbyDelay + (OnlineBot.Round > 0 ? LateNoticeMs : 0);
        public static readonly bool Screenshots = Int("BMPH_SHOTS", 0) == 1;

        // Modo mapas: grava câmeras, desenhos, materiais e prefabs de plataforma de cada nível (SceneDump).
        public static readonly bool DescribeScene = Int("BMPH_DESCRIBE_SCENE", 0) == 1;

        // Modo mapas: ordens para mudar a aparência da cena e fotografar cada mudança (SceneTweaks).
        public static readonly string TweaksFile = Text("BMPH_TWEAKS", "");

        // Índice da cópia que fecha no meio da partida, para testar queda de jogador (-1 = nenhuma).
        public static readonly int QuitIndex = Int("BMPH_QUIT_INDEX", -1);
        public static readonly int QuitRound = Int("BMPH_QUIT_ROUND", 2);

        // QuitIndex sai pelo menu de pausa em vez de fechar o jogo: aí o jogo devolve todos os outros à sala.
        public static readonly bool QuitThroughMenu = Int("BMPH_QUIT_MENU", 0) == 1;

        // Índice da cópia que some sem avisar em QuitRound, como quem perde a internet (-1 = nenhuma). O jogo devolve
        // todos ao menu, e o grupo se reúne de novo numa sala nova para as partidas que faltam.
        public static readonly int CrashIndex = Int("BMPH_CRASH_INDEX", -1);

        // Índice da cópia que fecha o jogo na sala, entre a primeira partida e a segunda (-1 = nenhuma). Os outros têm de
        // continuar juntos.
        public static readonly int LeaveRoomIndex = Int("BMPH_LEAVE_ROOM", -1);

        // Segundos, desde que a cena abriu, até QuitIndex ou LeaveRoomIndex sair. Com mais tempo que o normal, a saída cai no placar da
        // rodada, ou na sala com todos já prontos.
        private static readonly int leaveAfter = Int("BMPH_LEAVE_AFTER", 0);
        public static readonly float QuitAfterSeconds = leaveAfter > 0 ? leaveAfter : 5f;
        public static readonly float LeaveRoomAfterSeconds = leaveAfter > 0 ? leaveAfter : 3f;

        // Quem saiu (QuitIndex ou LeaveRoomIndex, desde que não seja o dono da sala) abre o jogo de novo e aceita o convite
        // outra vez; a segunda partida só começa com todos. IsReturning marca o jogo reaberto.
        public static readonly bool LeaverComesBack = Int("BMPH_LEAVER_BACK", 0) == 1;
        public static readonly bool IsReturning = Int("BMPH_RETURNING", 0) == 1;
        public static int LeaverIndex => LeaveRoomIndex >= 0 ? LeaveRoomIndex : QuitIndex;

        // O dono da sala expulsa o último que entrou, clicando no avatar dele, antes da primeira partida.
        public static readonly bool KickLast = Int("BMPH_KICK_LAST", 0) == 1;

        // Muda as habilidades e as jogadas dos robôs de uma execução para outra.
        public static readonly int Seed = Int("BMPH_SEED", 0);

        // Cópia que roda sem o mod e aceita o convite mesmo assim (-1 = nenhuma).
        public static readonly int OutsiderIndex = Int("BMPH_OUTSIDER", -1);

        // Quantas vezes cada cópia aperta a seta de time antes de ficar pronta.
        public static readonly int TeamMoves = Int("BMPH_TEAM_MOVES", 0);

        // Partidas seguidas, voltando para a sala entre elas; cada uma com Rounds rodadas.
        public static readonly int Matches = Int("BMPH_MATCHES", 1);

        // Segundos até a última cópia aceitar o convite, já durante a primeira partida (0 = entra com os outros).
        public static readonly int LateSeconds = Int("BMPH_LATE", 0);
        public static bool IsLate => LateSeconds > 0 && Index == Count - 1;
        public static bool MissesFirstMatch => IsLate || IsReturning;

        // Segundos até a Steam desta cópia reconhecer quem acabou de entrar; até lá, o jogo descarta as mensagens dele.
        public static readonly int LateMembersSeconds = Int("BMPH_LATE_MEMBERS", 0);

        // Quanto o dono da sala demora para clicar em COMEÇAR depois que todos ficam prontos.
        public static readonly int LobbyWaitSeconds = Int("BMPH_LOBBY_WAIT", 0);

        // Quem perde troca uma habilidade antes da próxima rodada.
        public static readonly bool SwapAbilities = Int("BMPH_SWAP", 0) == 1;

        // Rodada em que todos morrem ao mesmo tempo (0 = nenhuma).
        public static readonly int DrawRound = Int("BMPH_DRAW_ROUND", 0);

        // Toda rodada dura exatamente isto, com todos vivos até o fim (0 = como no jogo).
        public static readonly int RoundSeconds = Int("BMPH_ROUND_SECONDS", 0);

        // Com a duração fixa, o time que ganha todas as rodadas (-1 = empate).
        public static readonly int WinningTeam = Int("BMPH_WINNING_TEAM", -1);

        // Segundos de rodada até a morte súbita, em que as plataformas afundam (0 = os 120 do jogo).
        public static readonly int SuddenDeathSeconds = Int("BMPH_SUDDEN_DEATH", 0);

        // Robôs que não se mexem: a rodada só acaba com a morte súbita.
        public static readonly bool IdleBots = Int("BMPH_IDLE", 0) == 1;
        public static readonly bool Storm = Int("BMPH_STORM", 0) == 1;
        public static readonly bool Camper = Int("BMPH_CAMPER", 0) == 1;
        public static readonly bool RecordStorm = Int("BMPH_RECORD_STORM", 0) == 1;

        // Teams por jogador, na ordem de entrada; vazio = o que o jogo e o mod escolherem.
        public static readonly int[] Teams = IntList("BMPH_TEAMS");
        // Nomes de habilidades que todos escolhem (ex.: "Beam"); vazio = aleatórias.
        public static readonly string[] Abilities = Text("BMPH_ABILITIES", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

        // Mais do que isto na mesma cena, com a simulação parada, é travamento; a cópia fecha e o motivo aparece no resumo.
        public static readonly int MaxSceneSeconds = Int("BMPH_SCENE_SECONDS", 75);

        // Modo online: cada cópia joga também uma partida local com este número de pessoas antes da online e outra depois,
        // sem fechar o jogo (0 = só a online).
        public static readonly int LocalAround = Int("BMPH_LOCAL_AROUND", 0);

        // Modo local: quantas pessoas, qual delas usa teclado e mouse (0 = nenhuma) e quantas habilidades cada uma leva
        // (0 = o que estiver nas configurações do jogo).
        public static readonly int LocalPlayers = LocalAround > 0 ? LocalAround : Int("BMPH_PLAYERS", 8);
        public static readonly int KeyboardPerson = Int("BMPH_KEYBOARD_PERSON", 1);
        public static readonly int AbilityCount = Int("BMPH_ABILITY_COUNT", 0);

        // Cópias que usam controle em vez de teclado e mouse (pacotes de input de outro tamanho).
        public static readonly int GamepadEvery = Int("BMPH_GAMEPAD_EVERY", 0);

        public static bool Enabled => Index >= 0;

        // Quem cria a sala e convida; se foi essa cópia que caiu, a seguinte assume.
        public static int HostIndex => CrashIndex == 0 && OnlineBot.Round > 0 ? 1 : 0;
        public static bool IsHost => Index == HostIndex;

        private static string Text(string name, string fallback)
        {
            string value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        private static int Int(string name, int fallback)
        {
            return int.TryParse(Text(name, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;
        }

        private static double Number(string name, double fallback)
        {
            return double.TryParse(Text(name, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : fallback;
        }

        // "2:150:4,3:80" para a cópia 2 = { 150, 4 }: o que vale para esta cópia em uma lista de "cópia:valores".
        private static int[] ForThisCopy(string name)
        {
            foreach (string entry in Text(name, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int[] parts = Array.ConvertAll(entry.Split(':'), part => int.Parse(part.Trim(), CultureInfo.InvariantCulture));
                if (parts[0] == Index)
                {
                    return parts.AsSpan(1).ToArray();
                }
            }

            return Array.Empty<int>();
        }

        private static int[] IntList(string name)
        {
            string text = Text(name, "");
            if (text.Length == 0)
            {
                return Array.Empty<int>();
            }

            return Array.ConvertAll(text.Split(','), part => int.Parse(part.Trim(), CultureInfo.InvariantCulture));
        }
    }
}
