using System.Text;
using AlertHawk.Monitoring.Infrastructure.Utils;
using k8s;
using k8s.KubeConfigModels;
using k8s.Models;

namespace AlertHawk.Monitoring.Infrastructure.MonitorRunner;

public interface IK8sNodeClient
{
    Task<IList<V1Node>> ListNodesAsync(string? base64KubeConfig);
}

public class K8sNodeClient : IK8sNodeClient
{
    public async Task<IList<V1Node>> ListNodesAsync(string? base64KubeConfig)
    {
        var kubeConfig = KubeConfigValidator.Parse(base64KubeConfig);

        var config = KubernetesClientConfiguration.BuildConfigFromConfigObject(kubeConfig);
        config.FirstMessageHandlerSetup = handler => handler.ConnectCallback = OutboundConnectionGuard.ConnectAsync;

        using var client = new Kubernetes(config);
        var nodes = await client.CoreV1.ListNodeAsync();
        return nodes.Items;
    }
}

public class InvalidKubeConfigException(string message) : Exception(message);

/// <summary>
/// Kubeconfigs are user-supplied, so only inline credentials are accepted. Anything that makes the client
/// run a process (exec plugins, auth providers) or read a file from this container is rejected.
/// </summary>
public static class KubeConfigValidator
{
    public static K8SConfiguration Parse(string? base64KubeConfig)
    {
        if (string.IsNullOrWhiteSpace(base64KubeConfig))
        {
            throw new InvalidKubeConfigException("No kubeconfig configured for this monitor");
        }

        K8SConfiguration config;
        try
        {
            var yaml = Encoding.UTF8.GetString(Convert.FromBase64String(base64KubeConfig));
            config = KubernetesYaml.Deserialize<K8SConfiguration>(yaml);
        }
        catch (Exception ex) when (ex is FormatException or YamlDotNet.Core.YamlException)
        {
            throw new InvalidKubeConfigException("Kubeconfig is not valid base64-encoded YAML");
        }

        if (config == null)
        {
            throw new InvalidKubeConfigException("Kubeconfig is empty");
        }

        foreach (var user in config.Users ?? Enumerable.Empty<User>())
        {
            var credentials = user.UserCredentials;
            if (credentials == null)
            {
                continue;
            }

            if (credentials.ExternalExecution != null)
            {
                throw new InvalidKubeConfigException($"User '{user.Name}': exec credential plugins are not allowed");
            }

            if (credentials.AuthProvider != null)
            {
                throw new InvalidKubeConfigException($"User '{user.Name}': auth-provider plugins are not allowed");
            }

            if (!string.IsNullOrEmpty(credentials.ClientCertificate) || !string.IsNullOrEmpty(credentials.ClientKey))
            {
                throw new InvalidKubeConfigException(
                    $"User '{user.Name}': use client-certificate-data / client-key-data instead of file paths");
            }
        }

        foreach (var cluster in config.Clusters ?? Enumerable.Empty<Cluster>())
        {
            if (!string.IsNullOrEmpty(cluster.ClusterEndpoint?.CertificateAuthority))
            {
                throw new InvalidKubeConfigException(
                    $"Cluster '{cluster.Name}': use certificate-authority-data instead of a file path");
            }
        }

        return config;
    }
}
