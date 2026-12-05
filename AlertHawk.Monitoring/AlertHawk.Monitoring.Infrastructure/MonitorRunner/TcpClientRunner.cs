using AlertHawk.Monitoring.Domain.Entities;
using AlertHawk.Monitoring.Domain.Interfaces.MonitorRunners;
using AlertHawk.Monitoring.Domain.Interfaces.Producers;
using AlertHawk.Monitoring.Domain.Interfaces.Repositories;
using AlertHawk.Monitoring.Infrastructure.Utils;
using Microsoft.Extensions.Logging;
using System.Net.Sockets;

namespace AlertHawk.Monitoring.Infrastructure.MonitorRunner;

public class TcpClientRunner : ITcpClientRunner
{
    private readonly INotificationProducer _notificationProducer;
    private readonly IMonitorRepository _monitorRepository;
    private readonly IMonitorHistoryRepository _monitorHistoryRepository;
    private readonly ISystemConfigurationRepository _systemConfigurationRepository;
    private readonly ILogger<TcpClientRunner> _logger;

    public TcpClientRunner(IMonitorRepository monitorRepository, INotificationProducer notificationProducer, IMonitorHistoryRepository monitorHistoryRepository, ISystemConfigurationRepository systemConfigurationRepository, ILogger<TcpClientRunner> logger)
    {
        _monitorRepository = monitorRepository;
        _notificationProducer = notificationProducer;
        _monitorHistoryRepository = monitorHistoryRepository;
        _systemConfigurationRepository = systemConfigurationRepository;
        _logger = logger;
    }

    public async Task<bool> CheckTcpAsync(MonitorTcp monitorTcp)
    {
        // Check if monitor execution is disabled (system maintenance mode)
        if (await _systemConfigurationRepository.IsMonitorExecutionDisabled())
        {
            _logger.LogInformation("Monitor execution is disabled. Skipping TCP monitor check for MonitorId: {MonitorId}", monitorTcp.MonitorId);
            return false;
        }
        bool isConnected = false;
        int retries = 0;
        int retryIntervalMilliseconds = 3000;

        while (!isConnected && retries < monitorTcp.Retries)
        {
            try
            {
                isConnected = await MakeTcpCall(monitorTcp);
                var monitorHistory = new MonitorHistory
                {
                    MonitorId = monitorTcp.MonitorId,
                    Status = isConnected,
                    TimeStamp = DateTime.UtcNow,
                    StatusCode = 0,
                    ResponseMessage = $"Success to establish a connection to {monitorTcp.IP}:{monitorTcp.Port}",
                    ResponseTime = 0,
                    HttpVersion = ""
                };

                if (isConnected)
                {
                    await _monitorHistoryRepository.SaveMonitorHistory(monitorHistory);
                    await _monitorRepository.UpdateMonitorStatus(monitorTcp.MonitorId, isConnected, 0);

                    if (!monitorTcp.LastStatus)
                    {
                        await _notificationProducer.HandleSuccessTcpNotifications(monitorTcp);
                    }
                }
                else
                {
                    retries++;
                    if (retries < monitorTcp.Retries)
                    {
                        await Task.Delay(retryIntervalMilliseconds);
                    }
                }
            }
            catch (Exception)
            {
                retries++;
                if (retries < monitorTcp.Retries)
                {
                    await Task.Delay(retryIntervalMilliseconds);
                }
            }
        }

        if (!isConnected)
        {
            var monitorHistory = new MonitorHistory
            {
                MonitorId = monitorTcp.MonitorId,
                Status = isConnected,
                TimeStamp = DateTime.UtcNow,
                StatusCode = 0,
                ResponseMessage =
                    $"Failed to establish a connection to {monitorTcp.IP}:{monitorTcp.Port} after {monitorTcp.Retries} retries. Response: {monitorTcp.Response}",
                ResponseTime = 0,
                HttpVersion = ""
            };

            await _monitorHistoryRepository.SaveMonitorHistory(monitorHistory);
            await _monitorRepository.UpdateMonitorStatus(monitorTcp.MonitorId, isConnected, 0);

            if (monitorTcp.LastStatus)
            {
                await _notificationProducer.HandleFailedTcpNotifications(monitorTcp);
            }
        }

        return isConnected;
    }

    public async Task<bool> MakeTcpCall(MonitorTcp monitorTcp)
    {
        using var tcpClient = new TcpClient();
        using var cancellationTokenSource = new CancellationTokenSource();
        var timeoutMilliseconds = monitorTcp.Timeout * 1000;
        cancellationTokenSource.CancelAfter(timeoutMilliseconds);

        try
        {
            var addresses = await OutboundConnectionGuard.ResolveAllowedAsync(monitorTcp.IP, cancellationTokenSource.Token);
            await tcpClient.ConnectAsync(addresses, monitorTcp.Port, cancellationTokenSource.Token);
            return tcpClient.Connected;
        }
        catch (OutboundConnectionBlockedException ex)
        {
            _logger.LogWarning("TCP monitor {MonitorId} blocked: {Message}", monitorTcp.MonitorId, ex.Message);
            return false;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
