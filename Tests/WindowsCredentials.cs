using AdhdFocusOverlay;

internal static class WindowsCredentials
{
    internal static void Run(Action<bool, string> check)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true")
            return;

        // A fresh numeric target outside the real provider list, only on the Windows runner.
        var test = (Provider)Random.Shared.Next(100000, int.MaxValue);
        check(CredentialStore.Read(test) == null, "Isoliertes Testziel");
        try
        {
            var value = Guid.NewGuid().ToString();
            CredentialStore.Save(test, value);
            check(CredentialStore.Read(test) == value, "Windows-Anmeldeinformation lesen");
            CredentialStore.Save(test, value + "-new");
            check(CredentialStore.Read(test) == value + "-new", "Windows-Anmeldeinformation ersetzen");
        }
        finally { CredentialStore.Delete(test); }
        check(CredentialStore.Read(test) == null, "Windows-Anmeldeinformation löschen");
    }
}
