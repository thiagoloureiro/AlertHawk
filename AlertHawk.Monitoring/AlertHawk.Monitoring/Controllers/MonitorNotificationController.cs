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
    public class MonitorNotificationController : MonitoringControllerBase
    {
        private readonly IMonitorNotificationService _monitorNotificationService;
        private readonly IMonitorAccessService _monitorAccessService;

        public MonitorNotificationController(IMonitorNotificationService monitorNotificationService,
            IMonitorAccessService monitorAccessService)
        {
            _monitorNotificationService = monitorNotificationService;
            _monitorAccessService = monitorAccessService;
        }

        [SwaggerOperation(Summary = "Retrieves a List of all Notifications by Monitor")]
        [ProducesResponseType(typeof(IEnumerable<MonitorNotification>), StatusCodes.Status200OK)]
        [HttpGet("monitorNotifications/{id}")]
        public async Task<IActionResult> GetMonitorNotification(int id)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            var result = await _monitorNotificationService.GetMonitorNotifications(id);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Add Notification to Monitor")]
        [ProducesResponseType(typeof(IEnumerable<MonitorNotification>), StatusCodes.Status200OK)]
        [HttpPost("addMonitorNotification")]
        public async Task<IActionResult> AddMonitorNotification([FromBody] MonitorNotification monitorNotification)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, monitorNotification.MonitorId))
            {
                return AccessDenied();
            }

            var notifications = await _monitorNotificationService.GetMonitorNotifications(monitorNotification.MonitorId);

            if (notifications.Any(x => x.NotificationId == monitorNotification.NotificationId))
            {
                return BadRequest("Notification already exists for this monitor");
            }

            await _monitorNotificationService.AddMonitorNotification(monitorNotification);
            return Ok();
        }

        [SwaggerOperation(Summary = "Remove Notification from Monitor")]
        [ProducesResponseType(typeof(IEnumerable<MonitorNotification>), StatusCodes.Status200OK)]
        [HttpPost("removeMonitorNotification")]
        public async Task<IActionResult> RemoveMonitorNotification([FromBody] MonitorNotification monitorNotification)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, monitorNotification.MonitorId))
            {
                return AccessDenied();
            }

            await _monitorNotificationService.RemoveMonitorNotification(monitorNotification);
            return Ok();
        }

        [SwaggerOperation(Summary = "Add Notification to Monitor Group")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("addMonitorGroupNotification")]
        public async Task<IActionResult> AddMonitorGroupNotification(
            [FromBody] MonitorGroupNotification monitorGroupNotification)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, monitorGroupNotification.MonitorGroupId))
            {
                return AccessDenied();
            }

            await _monitorNotificationService.AddMonitorGroupNotification(monitorGroupNotification);
            return Ok();
        }

        [SwaggerOperation(Summary = "Remove Notification from Monitor Group")]
        [ProducesResponseType(typeof(IEnumerable<MonitorNotification>), StatusCodes.Status200OK)]
        [HttpPost("removeMonitorGroupNotification")]
        public async Task<IActionResult> RemoveMonitorGroupNotification(
            [FromBody] MonitorGroupNotification monitorGroupNotification)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, monitorGroupNotification.MonitorGroupId))
            {
                return AccessDenied();
            }

            await _monitorNotificationService.RemoveMonitorGroupNotification(monitorGroupNotification);
            return Ok();
        }
    }
}
