using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // A cópia que tira fotos precisa de uma janela de verdade; ela vai para fora da tela, sem tomar o foco.
    internal static class WindowPlacement
    {
        private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

        private const uint NoSize = 0x0001;
        private const uint NoActivate = 0x0010;
        private static readonly IntPtr Bottom = new IntPtr(1);
        private static int attempts;

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        public static void Update()
        {
            if (Application.isBatchMode || attempts >= 120)
            {
                return;
            }

            attempts++;
            if (attempts != 1 && attempts % 20 != 0)
            {
                return;
            }

            uint mine = (uint)Process.GetCurrentProcess().Id;
            EnumWindows((window, _) =>
            {
                GetWindowThreadProcessId(window, out uint owner);
                if (owner == mine && IsWindowVisible(window))
                {
                    SetWindowPos(window, Bottom, -4000, 40, 0, 0, NoSize | NoActivate);
                }

                return true;
            }, IntPtr.Zero);
        }
    }
}
