using AlertHawk.Monitoring.Infrastructure.MonitorRunner;
using AlertHawk.Monitoring.Tests.Utils;

namespace AlertHawk.Monitoring.Tests.SecurityTests;

public class KubeConfigValidatorTests
{
    [Fact]
    public void InlineTokenKubeConfig_IsAccepted()
    {
        var config = KubeConfigValidator.Parse(TestKubeConfigs.Valid);

        Assert.Equal("https://k8s.example.com:6443", config.Clusters.Single().ClusterEndpoint.Server);
    }

    [Fact]
    public void ExecPlugin_IsRejected()
    {
        var ex = Assert.Throws<InvalidKubeConfigException>(() => KubeConfigValidator.Parse(TestKubeConfigs.WithExec));
        Assert.Contains("exec", ex.Message);
    }

    [Fact]
    public void AuthProvider_IsRejected()
    {
        Assert.Throws<InvalidKubeConfigException>(() => KubeConfigValidator.Parse(TestKubeConfigs.WithAuthProvider));
    }

    [Fact]
    public void ClientCertificateFilePaths_AreRejected()
    {
        Assert.Throws<InvalidKubeConfigException>(() =>
            KubeConfigValidator.Parse(TestKubeConfigs.WithClientCertificatePath));
    }

    [Fact]
    public void CertificateAuthorityFilePath_IsRejected()
    {
        Assert.Throws<InvalidKubeConfigException>(() =>
            KubeConfigValidator.Parse(TestKubeConfigs.WithCertificateAuthorityPath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-base64!!")]
    public void MissingOrMalformedKubeConfig_IsRejected(string? kubeConfig)
    {
        Assert.Throws<InvalidKubeConfigException>(() => KubeConfigValidator.Parse(kubeConfig));
    }
}
