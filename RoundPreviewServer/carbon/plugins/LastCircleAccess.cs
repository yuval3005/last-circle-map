using System;
using System.Collections.Generic;
using System.Linq;

namespace Oxide.Plugins
{
    [Info("LastCircleAccess", "Copilot", "0.1.0")]
    [Description("Steam-ID allowlist for the Last Circle online preview.")]
    public class LastCircleAccess : RustPlugin
    {
        private bool _online;
        private HashSet<string> _allowed = new HashSet<string>(StringComparer.Ordinal);

        private void Init()
        {
            _online = Environment.GetEnvironmentVariable("LAST_CIRCLE_ACCESS_MODE") == "online";
            if (!_online)
                return;

            var value = Environment.GetEnvironmentVariable("LAST_CIRCLE_ALLOWED_STEAM_IDS") ?? "";
            _allowed = new HashSet<string>(value.Split(',').Where(IsSteamId), StringComparer.Ordinal);
            if (_allowed.Count == 0)
                PrintError("Online allowlist is empty: all connections will be rejected.");
        }

        private void OnServerInitialized()
        {
            if (_online)
                Puts($"Online Steam-ID allowlist active with {_allowed.Count} entries.");
            else
                Puts("Online allowlist inactive: this is a local preview launch.");
        }

        private object CanClientLogin(Network.Connection connection)
        {
            if (!_online)
                return null;
            if (connection != null && _allowed.Contains(connection.userid.ToString()))
                return null;
            return "This test server is restricted to invited Steam accounts.";
        }

        private static bool IsSteamId(string value)
        {
            return value.Length == 17 && value.All(c => c >= '0' && c <= '9');
        }
    }
}
