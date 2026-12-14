namespace Budget.Mobile.Helpers;

public static class VersionComparisonHelper
{
    public static bool IsRemoteNewer(string localDisplay, int localCode, string? remoteVersion, int remoteCode)
    {
        if (localCode > 0 && remoteCode > 0)
            return remoteCode > localCode;

        if (Version.TryParse(localDisplay, out var vLocal) &&
            Version.TryParse(remoteVersion, out var vRemote))
        {
            return vRemote > vLocal;
        }

        return false;
    }
}
