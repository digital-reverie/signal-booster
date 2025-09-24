namespace SignalBooster.Cli.Helpers;

public static class ConfigHelper
{
    public static string GetUserConfigPath(string appName)
    {
        if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, appName, "config.json");
        }

        // macOS: also uses ~/Library/Application Support by convention, but AppData maps acceptably here;
        // prefer XDG for Linux/Unix.
        var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (!string.IsNullOrWhiteSpace(xdg))
            return Path.Combine(xdg, appName, "config.json");

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".config", appName, "config.json");
    }
}