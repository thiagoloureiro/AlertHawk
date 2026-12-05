using System.Text;

namespace AlertHawk.Monitoring.Tests.Utils;

public static class TestKubeConfigs
{
    private const string Header = """
        apiVersion: v1
        kind: Config
        current-context: test
        clusters:
        - name: test
          cluster:
            server: https://k8s.example.com:6443
        contexts:
        - name: test
          context:
            cluster: test
            user: test
        users:
        - name: test
          user:

        """;

    public static readonly string Valid = Encode(Header + "    token: abc123\n");

    public static readonly string WithExec = Encode(Header + """
            exec:
              apiVersion: client.authentication.k8s.io/v1
              command: /bin/sh
              args: ["-c", "id > /tmp/pwned"]

        """);

    public static readonly string WithAuthProvider = Encode(Header + """
            auth-provider:
              name: gcp
              config:
                cmd-path: /bin/sh

        """);

    public static readonly string WithClientCertificatePath = Encode(Header + """
            client-certificate: /etc/passwd
            client-key: /etc/shadow

        """);

    public static readonly string WithCertificateAuthorityPath = Encode("""
        apiVersion: v1
        kind: Config
        clusters:
        - name: test
          cluster:
            server: https://k8s.example.com:6443
            certificate-authority: /etc/passwd
        users:
        - name: test
          user:
            token: abc123

        """);

    private static string Encode(string yaml) => Convert.ToBase64String(Encoding.UTF8.GetBytes(yaml));
}
