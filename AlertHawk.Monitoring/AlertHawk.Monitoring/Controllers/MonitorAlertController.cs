using AlertHawk.Monitoring.Domain.Entities;
using AlertHawk.Monitoring.Domain.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace AlertHawk.Monitoring.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class MonitorAlertController : MonitoringControllerBase
    {
        private readonly IMonitorAlertService _monitorAlertService;
        private readonly IMonitorAccessService _monitorAccessService;

        public MonitorAlertController(IMonitorAlertService monitorAlertService,
            IMonitorAccessService monitorAccessService)
        {
            _monitorAlertService = monitorAlertService;
            _monitorAccessService = monitorAccessService;
        }

        [SwaggerOperation(Summary = "Retrieves a list of Monitor Alerts")]
        [ProducesResponseType(typeof(List<MonitorAlert>), StatusCodes.Status200OK)]
        [HttpGet("monitorAlerts/{monitorId}/{days}")]
        public async Task<IActionResult> GetMonitorAlerts(int? monitorId = 0, int? days = 30, MonitorEnvironment? environment = MonitorEnvironment.All)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            if (monitorId > 0 && !await _monitorAccessService.CanAccessMonitor(jwtToken, monitorId.Value))
            {
                return AccessDenied();
            }

            var result = await _monitorAlertService.GetMonitorAlerts(monitorId, days, environment, jwtToken);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves a list of Monitor Alerts")]
        [ProducesResponseType(typeof(List<MonitorAlert>), StatusCodes.Status200OK)]
        [HttpGet("monitorAlerts/{monitorId}/{days}/{environment}")]
        public async Task<IActionResult> GetMonitorAlertsByEnvironment(int? monitorId = 0, int? days = 30, MonitorEnvironment? environment = MonitorEnvironment.All)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            if (monitorId > 0 && !await _monitorAccessService.CanAccessMonitor(jwtToken, monitorId.Value))
            {
                return AccessDenied();
            }

            var result = await _monitorAlertService.GetMonitorAlerts(monitorId, days, environment, jwtToken);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves a list of Monitor Alerts in Excel format")]
        [ProducesResponseType(typeof(List<MonitorAlert>), StatusCodes.Status200OK)]
        [HttpGet("monitorAlertsReport/{monitorId}/{days}/{environment}/{reportType}")]
        public async Task<IActionResult> GetMonitorAlertsReport(int? monitorId = 0, int? days = 30, MonitorEnvironment? environment = MonitorEnvironment.All,
            ReportType reportType = ReportType.Excel)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            if (monitorId > 0 && !await _monitorAccessService.CanAccessMonitor(jwtToken, monitorId.Value))
            {
                return AccessDenied();
            }

            var stream = await _monitorAlertService.GetMonitorAlertsReport(monitorId, days, jwtToken, environment, reportType);

            if (reportType == ReportType.Excel)
            {
                var fileName = $"MonitorAlerts_{DateTime.UtcNow:yyyyMMdd}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }

            return BadRequest("Invalid Report Type");
        }
        
        [SwaggerOperation(Summary = "Retrieves a list of Monitor Alerts by MonitorGroup")]
        [ProducesResponseType(typeof(List<MonitorAlert>), StatusCodes.Status200OK)]
        [HttpGet("monitorAlertsByMonitorGroup/{monitorGroupId}/{days}")]
        public async Task<IActionResult> GetMonitorAlertsByMonitorGroup(int monitorGroupId = 0, int? days = 30, MonitorEnvironment? environment = MonitorEnvironment.All)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            if (!await _monitorAccessService.CanAccessGroup(jwtToken, monitorGroupId))
            {
                return AccessDenied();
            }

            var result = await _monitorAlertService.GetMonitorAlertsByMonitorGroup(monitorGroupId, days, environment, jwtToken);
            return Ok(result);
        }
    }
}
