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
    public class MonitorHistoryController : MonitoringControllerBase
    {
        private readonly IMonitorService _monitorService;
        private readonly IMonitorHistoryService _monitorHistoryService;
        private readonly IMonitorAccessService _monitorAccessService;

        public MonitorHistoryController(IMonitorService monitorService, IMonitorHistoryService monitorHistoryService,
            IMonitorAccessService monitorAccessService)
        {
            _monitorService = monitorService;
            _monitorHistoryService = monitorHistoryService;
            _monitorAccessService = monitorAccessService;
        }

        [SwaggerOperation(Summary = "Retrieves the history of the Monitor, limited to 10k rows")]
        [ProducesResponseType(typeof(IEnumerable<MonitorHistory>), StatusCodes.Status200OK)]
        [HttpGet("MonitorHistory/{id}")]
        public async Task<IActionResult> GetMonitorHistory(int id)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            var result = await _monitorHistoryService.GetMonitorHistory(id);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves the history of the Monitor, by Id and Number of Days, with Downsampling option")]
        [ProducesResponseType(typeof(IEnumerable<MonitorHistory>), StatusCodes.Status200OK)]
        [HttpGet("MonitorHistoryByIdDays/{id}/{days}/{downSampling}/{downSamplingFactor}")]
        public async Task<IActionResult> GetMonitorHistory(int id, int days, bool downSampling = false, int downSamplingFactor = 1)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            var result = await _monitorHistoryService.GetMonitorHistory(id, days, downSampling, downSamplingFactor);
            return Ok(result);
        }
        
        [SwaggerOperation(Summary = "Retrieves the history of the Monitor, by Id and Number of Days")]
        [ProducesResponseType(typeof(IEnumerable<MonitorHistory>), StatusCodes.Status200OK)]
        [HttpGet("MonitorHistoryByIdDays/{id}/{days}")]
        public async Task<IActionResult> GetMonitorHistory(int id, int days)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            var result = await _monitorHistoryService.GetMonitorHistory(id, days, false, 0);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves dashboard details like uptime % and cert information")]
        [ProducesResponseType(typeof(MonitorDashboard), StatusCodes.Status200OK)]
        [HttpGet("MonitorDashboardData/{id}")]
        public async Task<IActionResult> GetMonitorDashboardData(int id)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            var monitor = (await _monitorService.GetMonitorList()).FirstOrDefault(x => x.Id == id);
            var result = await _monitorService.GetMonitorDashboardData(id, monitor);
            return Ok(result);
        }

        [SwaggerOperation(Summary =
            "Retrieves dashboard details like uptime % and cert information for a list of monitors")]
        [ProducesResponseType(typeof(List<MonitorDashboard>), StatusCodes.Status200OK)]
        [HttpPost("MonitorDashboardDataList")]
        public async Task<IActionResult> GetMonitorDashboardDataList([FromBody] List<int> ids)
        {
            var jwtToken = JwtToken;
            if (!await _monitorAccessService.IsAdmin(jwtToken))
            {
                var accessible = await _monitorAccessService.GetAccessibleMonitorIds(jwtToken);
                ids = ids.Where(accessible.Contains).ToList();
            }

            var result = await _monitorService.GetMonitorDashboardDataList(ids);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Delete all monitor History by number of days - this operation is irreversible!")]
        [HttpDelete]
        public async Task<IActionResult> DeleteMonitorHistory(int days)
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied();
            }

            await _monitorHistoryService.DeleteMonitorHistory(days);
            return Ok();
        }

        [SwaggerOperation(Summary = "Monitor History count")]
        [ProducesResponseType(typeof(long), StatusCodes.Status200OK)]
        [HttpGet("GetMonitorHistoryCount")]
        public async Task<IActionResult> GetMonitorHistoryCount()
        {
            var result = await _monitorHistoryService.GetMonitorHistoryCount();
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Get Monitor History Retention")]
        [ProducesResponseType(typeof(MonitorSettings), StatusCodes.Status200OK)]
        [HttpGet("GetMonitorHistoryRetention")]
        public async Task<IActionResult> GetMonitorHistoryRetention()
        {
            var result = await _monitorHistoryService.GetMonitorHistoryRetention();
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Set Monitor History Retention")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("SetMonitorHistoryRetention")]
        public async Task<IActionResult> SetMonitorHistoryRetention([FromBody] MonitorSettings settings)
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied();
            }

            await _monitorHistoryService.SetMonitorHistoryRetention(settings.HistoryDaysRetention);
            return Ok();
        }

        [HttpGet("GetMonitorSecurityHeaders/{id}")]
        [ProducesResponseType(typeof(MonitorHttpHeaders), StatusCodes.Status200OK)]
        [SwaggerOperation(Summary = "Get the latest security headers for a given HTTP monitor")]
        public async Task<IActionResult> GetMonitorSecurityHeaders(int id)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            var monitorHeaders = await _monitorHistoryService.GetMonitorSecurityHeaders(id);
            return Ok(monitorHeaders);
        }
    }
}
