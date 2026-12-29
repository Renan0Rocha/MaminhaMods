using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BoplFixedMath;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace BoplLocalMultiplayer
{
    // Confere o modo jogar sem ninguém: faz a parte da pessoa com teclado e mouse simulados, do clique na vaga até a saída pelo
    // menu de pausa, e reclama se algo acontecer sem ela.
    internal sealed class HandMatchCheck : MonoBehaviour
    {
        private const float GameSpeed = 4f;

        private RockBot brain;
        private Player person;
        private bool playing;

        private static CharacterSelectBox[] Boxes => CharacterSelectHandler.selfRef.characterSelectBoxes;

        private static int Ready => Boxes.Count(box => box.menuState == CharSelectMenu.ready);

        private IEnumerator Start()
        {
            HarnessPlugin.AddMissingDevices();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            yield return WaitScene("CharacterSelect");
            yield return CheckRoomWaitsForPerson("sala aberta sozinha");
            yield return LocalMatch.Photo("sala-robos");

            yield return JoinRoom();
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(1f);
            yield return CheckRoomWaitsForPerson("a pessoa entrou e saiu");
            yield return JoinRoom();
            yield return LocalMatch.Photo("sala-pessoa");
            for (int round = 1; round <= TestSettings.Rounds; round++)
            {
                if (round == 1)
                {
                    yield return StartMatch();
                }

                yield return PlayRound(round);
                if (round < TestSettings.Rounds)
                {
                    yield return NextLevel();
                }
            }

            WinnerTriangleCanvas.instance.charStatsList.OnClick_AbilitySelect();
            yield return WaitScene("CharacterSelect");
            yield return new WaitForSecondsRealtime(3f);
            Expect(Ready == TestSettings.Robots && Boxes[0].UseskeyboardMouse && !CharacterSelectHandler.startButtonAvailable, "de volta à sala, os robôs prontos esperam a pessoa");
            yield return LocalMatch.Photo("sala-volta");
            yield return StartMatch();
            yield return new WaitForSecondsRealtime(3f);
            yield return Press(Key.Escape);
            yield return Press(Key.D);
            yield return LocalMatch.Photo("pausa");
            yield return Press(Key.Enter);
            yield return WaitScene("MainMenu");
            yield return new WaitForSecondsRealtime(4f);
            Expect(SceneManager.GetActiveScene().name == "MainMenu", "depois de sair pela pausa, o menu fica aberto");
            HarnessPlugin.FinishStage("modo jogar conferido");
        }

        private static void Expect(bool condition, string what)
        {
            HarnessPlugin.Log.LogInfo($"[jogar] {(condition ? "certo" : "ERRADO")}: {what}.");
        }

        private static IEnumerator CheckRoomWaitsForPerson(string when)
        {
            yield return new WaitForSecondsRealtime(5f);
            Expect(Boxes.Count(HandMatch.IsRobot) == TestSettings.Robots && Ready == TestSettings.Robots - 1 && !CharacterSelectHandler.startButtonAvailable
                && Boxes[0].menuState == CharSelectMenu.join, $"{when}: {TestSettings.Robots} robôs sentados, {Ready} prontos, vaga 1 livre e sem botão de começar");
        }

        private static IEnumerator JoinRoom()
        {
            LocalMatch.ClickOn((RectTransform)Boxes[0].joinColor.transform);
            yield return new WaitForSecondsRealtime(1.5f);
            Expect(Boxes[0].menuState == CharSelectMenu.select && Boxes[0].UseskeyboardMouse && Ready == TestSettings.Robots && !CharacterSelectHandler.startButtonAvailable,
                "a pessoa entrou com o mouse na vaga 1, e os robôs esperam por ela");
        }

        private IEnumerator StartMatch()
        {
            Boxes[0].OnEnterReady();
            yield return new WaitForSecondsRealtime(1f);
            Expect(CharacterSelectHandler.startButtonAvailable, "com a pessoa pronta, a partida pode começar");
            yield return Press(Key.Enter);
            yield return WaitRound();
        }

        private IEnumerator PlayRound(int round)
        {
            Expect(TestSettings.Levels.Length == 0 || GameSession.CurrentLevel() == HandMatch.LevelNow,
                $"rodada {round} em {SceneManager.GetActiveScene().name}, nível {GameSession.CurrentLevel()}");
            person = PlayerHandler.Get().PlayerList().Single(player => !HandMatch.IsRobot(player));
            brain = new RockBot(person, TestSettings.Seed * 31 + round);
            yield return LocalMatch.Photo($"rodada-{round}");
            playing = true;
            Time.timeScale = GameSpeed;
            float started = Time.realtimeSinceStartup;
            float nextPhoto = 0f;
            int photo = 0;
            while (!GameSessionHandler.GameIsPaused && Time.realtimeSinceStartup - started < TestSettings.MaxSceneSeconds)
            {
                if (TestSettings.Screenshots && (float)Updater.SimTimeSinceLevelLoaded > nextPhoto)
                {
                    HarnessPlugin.Screenshot($"rodada-{round}-{photo++}");
                    nextPhoto += 6f;
                }

                yield return null;
            }

            playing = false;
            Time.timeScale = 1f;
            Release();
            if (!GameSessionHandler.GameIsPaused)
            {
                HarnessPlugin.Quit($"TRAVOU: a rodada {round} não acabou");
                yield return new WaitForSecondsRealtime(60f);
            }

            int scene = SceneManager.GetActiveScene().handle;
            yield return new WaitForSecondsRealtime(round == 1 ? 10f : 4f);
            Expect(SceneManager.GetActiveScene().handle == scene, "o placar espera a pessoa");
            if (round == 1)
            {
                yield return LocalMatch.Photo("placar");
            }
        }

        private static IEnumerator NextLevel()
        {
            int before = SceneManager.GetActiveScene().handle;
            yield return Press(Key.Space);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().handle == before && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Expect(SceneManager.GetActiveScene().handle != before, "a pessoa passou o placar com espaço");
            yield return WaitRound();
        }

        private static IEnumerator WaitRound()
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().buildIndex < 6 || GameSessionHandler.selfRef == null || GameSessionHandler.GameIsPaused
                   || GameSessionHandler.selfRef.slimeControllers == null)
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    HarnessPlugin.Quit("TRAVOU: a rodada não abriu");
                    yield return new WaitForSecondsRealtime(60f);
                }

                yield return null;
            }
        }

        private static IEnumerator WaitScene(string name)
        {
            float deadline = Time.realtimeSinceStartup + 40f;
            while (SceneManager.GetActiveScene().name != name)
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    HarnessPlugin.Quit($"TRAVOU esperando {name}, na cena {SceneManager.GetActiveScene().name}");
                    yield return new WaitForSecondsRealtime(60f);
                }

                yield return null;
            }
        }

        private static IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            yield return new WaitForSecondsRealtime(0.15f);
            Release();
            yield return new WaitForSecondsRealtime(0.35f);
        }

        private static void Release()
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            InputSystem.QueueStateEvent(Mouse.current, new MouseState());
        }

        private void Update()
        {
            WindowPlacement.Update();
            // Em -Parados, o teclado simulado também espera para ver as duas descargas.
            if (playing && person != null && !TestSettings.IdleBots)
            {
                Send(brain.Decide());
            }
        }

        // Quem joga no teclado anda com WASD e mira com o mouse, ao mesmo tempo; o robô só tem uma direção.
        private void Send(InputPacket input)
        {
            var direction = (Vector2)Player.InputProfile.inputVectorFromByte(input.joystickAngle);
            bool aiming = input.ab1 || input.ab2 || input.ab3;
            var keys = new List<Key>();
            if (!aiming)
            {
                if (direction.x < -0.38f) { keys.Add(Key.A); }
                if (direction.x > 0.38f) { keys.Add(Key.D); }
                if (direction.y < -0.38f) { keys.Add(Key.S); }
                if (direction.y > 0.38f) { keys.Add(Key.W); }
            }

            if (input.jump) { keys.Add(Key.Space); }
            if (input.ab3) { keys.Add(Key.E); }
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys.ToArray()));

            // Com o míssil no ar, o jogo mede a mira a partir dele.
            Vector2 aim = (Vector2)(person.InSparkShot ? person.CustomAimAbilityPosition : person.Position) + direction * 10f;
            var mouse = new MouseState { position = Camera.main == null ? Vector2.zero : (Vector2)Camera.main.WorldToScreenPoint(aim) };
            InputSystem.QueueStateEvent(Mouse.current, mouse.WithButton(MouseButton.Left, input.ab1).WithButton(MouseButton.Right, input.ab2));
        }
    }
}
