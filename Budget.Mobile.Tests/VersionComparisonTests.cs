using Budget.Mobile.Helpers;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class VersionComparisonTests
{
    [Theory]
    [InlineData("1.0.10", 10, "1.0.11", 11, true)]
    [InlineData("1.0.10", 10, "1.0.10", 10, false)]
    [InlineData("1.0.12", 12, "1.0.11", 11, false)]
    [InlineData("1.0.0.42", 42, "1.0.0.43", 43, true)]
    [InlineData("1.0.0.42", 42, "1.0.0.42", 42, false)]
    [InlineData("1.0.0.1", 0, "1.0.0.2", 0, true)]
    [InlineData("1.0.0.2", 0, "1.0.0.2", 0, false)]
    [InlineData("invalid", 0, "also-invalid", 0, false)]
    public void IsRemoteNewer_EvaluatesCorrectly(
        string localDisplay,
        int localCode,
        string remoteVersion,
        int remoteCode,
        bool expected)
    {
        bool actual = VersionComparisonHelper.IsRemoteNewer(localDisplay, localCode, remoteVersion, remoteCode);
        Assert.Equal(expected, actual);
    }
}
