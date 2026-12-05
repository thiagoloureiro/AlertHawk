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
    public class MonitorGroupController : MonitoringControllerBase
    {
        private readonly IMonitorGroupService _monitorGroupService;
        private readonly IMonitorAccessService _monitorAccessService;

        public MonitorGroupController(IMonitorGroupService monitorGroupService,
            IMonitorAccessService monitorAccessService)
        {
            _monitorGroupService = monitorGroupService;
            _monitorAccessService = monitorAccessService;
        }

        [SwaggerOperation(Summary = "Retrieves a List of all Monitor Groups (admins get every group, users get their own)")]
        [ProducesResponseType(typeof(IEnumerable<MonitorGroup>), StatusCodes.Status200OK)]
        [HttpGet("monitorGroupList")]
        [Authorize]
        public async Task<IActionResult> GetMonitorGroupList()
        {
            var jwtToken = JwtToken;
            var result = await _monitorGroupService.GetMonitorGroupList();
            if (await _monitorAccessService.IsAdmin(jwtToken))
            {
                return Ok(result);
            }

            var groupIds = await _monitorAccessService.GetAccessibleGroupIds(jwtToken);
            return Ok(result?.Where(g => groupIds.Contains(g.Id)));
        }

        [SwaggerOperation(Summary =
            "Retrieves a List of all Monitor Groups By User Token")]
        [ProducesResponseType(typeof(IEnumerable<MonitorGroup>), StatusCodes.Status200OK)]
        [HttpGet("monitorGroupListByUser")]
        [Authorize]
        public async Task<IActionResult> GetMonitorGroupListByUser()
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            var result = await _monitorGroupService.GetMonitorGroupList(jwtToken);
            return Ok(result);
        }

        [SwaggerOperation(Summary =
            "Retrieves a List of all Monitor Groups (including monitor list + dashboard data) By User Token")]
        [ProducesResponseType(typeof(IEnumerable<MonitorGroup>), StatusCodes.Status200OK)]
        [HttpGet("monitorDashboardGroupListByUser")]
        [Authorize]
        public async Task<IActionResult> GetMonitorDashboardGroupListByUser()
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            var result = await _monitorGroupService.GetMonitorDashboardGroupListByUser(jwtToken);
            return Ok(result);
        }

        [SwaggerOperation(Summary =
            "Retrieves a List of all Monitor Groups (including monitor list + dashboard data) By User Token and Environment")]
        [ProducesResponseType(typeof(IEnumerable<MonitorGroup>), StatusCodes.Status200OK)]
        [HttpGet("monitorDashboardGroupListByUser/{environment}")]
        [Authorize]
        public async Task<IActionResult> GetMonitorDashboardGroupListByUser(
            MonitorEnvironment environment = MonitorEnvironment.Production)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            var result = await _monitorGroupService.GetMonitorGroupListByEnvironment(jwtToken, environment);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves a Monitor Group By Id")]
        [ProducesResponseType(typeof(MonitorGroup), StatusCodes.Status200OK)]
        [HttpGet("monitorGroup/{id}")]
        public async Task<IActionResult> GetMonitorGroupById(int id)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, id))
            {
                return AccessDenied();
            }

            var result = await _monitorGroupService.GetMonitorGroupById(id);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Add Monitors to a Group")]
        [ProducesResponseType(typeof(MonitorGroup), StatusCodes.Status200OK)]
        [HttpPost("addMonitorToGroup")]
        public async Task<IActionResult> AddMonitorToGroup([FromBody] MonitorGroupItems monitorGroupItems)
        {
            // Moving a monitor needs rights on both the monitor (its current group) and the destination group.
            var jwtToken = JwtToken;
            if (!await _monitorAccessService.CanAccessMonitor(jwtToken, monitorGroupItems.MonitorId) ||
                !await _monitorAccessService.CanAccessGroup(jwtToken, monitorGroupItems.MonitorGroupId))
            {
                return AccessDenied();
            }

            await _monitorGroupService.AddMonitorToGroup(monitorGroupItems);
            return Ok();
        }

        [SwaggerOperation(Summary = "Create a Monitor Group")]
        [ProducesResponseType(typeof(MonitorGroup), StatusCodes.Status200OK)]
        [HttpPost("addMonitorGroup")]
        public async Task<IActionResult> AddMonitorGroup([FromBody] MonitorGroup monitorGroup)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            await _monitorGroupService.AddMonitorGroup(monitorGroup, jwtToken);
            return Ok();
        }

        [SwaggerOperation(Summary = "Update a Monitor Group")]
        [ProducesResponseType(typeof(MonitorGroup), StatusCodes.Status200OK)]
        [HttpPost("updateMonitorGroup")]
        public async Task<IActionResult> UpdateMonitorGroup([FromBody] MonitorGroup monitorGroup)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, monitorGroup.Id))
            {
                return AccessDenied();
            }

            await _monitorGroupService.UpdateMonitorGroup(monitorGroup);
            return Ok();
        }

        [SwaggerOperation(Summary = "Delete a Monitor Group")]
        [ProducesResponseType(typeof(MonitorGroup), StatusCodes.Status200OK)]
        [HttpDelete("deleteMonitorGroup/{id}")]
        public async Task<IActionResult> DeleteMonitorGroup(int id)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            if (!await _monitorAccessService.CanAccessGroup(jwtToken, id))
            {
                return AccessDenied();
            }

            var monitorGroup = await _monitorGroupService.GetMonitorGroupById(id);
            if (monitorGroup.Id == 0)
            {
                return BadRequest("monitorGroups.monitorNotFound");
            }
            else if (monitorGroup.Monitors != null && monitorGroup.Monitors.Any())
            {
                return BadRequest("monitorGroups.hasItemsFound");
            }

            await _monitorGroupService.DeleteMonitorGroup(jwtToken, id);
            return Ok();
        }

        [SwaggerOperation(Summary = "Remove Monitors from the Group")]
        [ProducesResponseType(typeof(MonitorGroup), StatusCodes.Status200OK)]
        [HttpDelete("removeMonitorFromGroup")]
        public async Task<IActionResult> RemoveMonitorFromGroup([FromBody] MonitorGroupItems monitorGroupItems)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, monitorGroupItems.MonitorGroupId))
            {
                return AccessDenied();
            }

            await _monitorGroupService.RemoveMonitorFromGroup(monitorGroupItems);
            return Ok();
        }
    }
}
