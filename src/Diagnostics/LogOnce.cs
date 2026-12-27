using System.Collections.Generic;

namespace BoplMorePlayers.Diagnostics
{
    // Registra só a primeira ocorrência de cada chave. Tudo que pode se repetir a cada pacote ou frame passa por aqui,
    // para que um problema contínuo não encha o LogOutput.log.
    internal static class LogOnce
    {
        private static readonly HashSet<string> loggedKeys = new HashSet<string>();

        public static void Info(string key, string message)
        {
            if (loggedKeys.Add(key))
            {
                Plugin.Log.LogInfo(message);
            }
        }

        public static void Warning(string key, string message)
        {
            if (loggedKeys.Add(key))
            {
                Plugin.Log.LogWarning(message);
            }
        }

        public static void Error(string key, string message)
        {
            if (loggedKeys.Add(key))
            {
                Plugin.Log.LogError(message);
            }
        }

        public static void Debug(string key, string message)
        {
            if (loggedKeys.Add(key))
            {
                Plugin.Log.LogDebug(message);
            }
        }
    }
}
