using System.Diagnostics.CodeAnalysis;
using AlertHawk.Authentication.Domain.Custom;
using AlertHawk.Monitoring.Domain.Classes;
using AlertHawk.Monitoring.Domain.Entities;
using AlertHawk.Monitoring.Domain.Interfaces.Services;
using AlertHawk.Monitoring.Infrastructure.MonitorRunner;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Swashbuckle.AspNetCore.Annotations;
using System.Text;

namespace AlertHawk.Monitoring.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class MonitorController : MonitoringControllerBase
    {
        private readonly IMonitorService _monitorService;
        private readonly IMonitorAgentService _monitorAgentService;
        private readonly IMonitorGroupService _monitorGroupService;
        private readonly Domain.Interfaces.Repositories.ISystemConfigurationRepository _systemConfigurationRepository;
        private readonly IMonitorAccessService _monitorAccessService;

        public MonitorController(IMonitorService monitorService, IMonitorAgentService monitorAgentService,
            IMonitorGroupService monitorGroupService, Domain.Interfaces.Repositories.ISystemConfigurationRepository systemConfigurationRepository,
            IMonitorAccessService monitorAccessService)
        {
            _monitorService = monitorService;
            _monitorAgentService = monitorAgentService;
            _monitorGroupService = monitorGroupService;
            _systemConfigurationRepository = systemConfigurationRepository;
            _monitorAccessService = monitorAccessService;
        }

        [SwaggerOperation(Summary = "Get MonitorById")]
        [ProducesResponseType(typeof(Domain.Entities.Monitor), StatusCodes.Status200OK)]
        [HttpGet("monitor/{id}")]
        public async Task<IActionResult> GetMonitorById(int id)
        {
            var jwtToken = JwtToken;
            if (string.IsNullOrEmpty(jwtToken))
            {
                return BadRequest("Invalid Token");
            }

            if (!await _monitorAccessService.CanAccessMonitor(jwtToken, id))
            {
                return AccessDenied();
            }

            var result = await _monitorService.GetMonitorById(id);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves detailed status for the current monitor Agent")]
        [ProducesResponseType(typeof(MonitorStatusDashboard), StatusCodes.Status200OK)]
        [HttpGet("monitorStatusDashboard/{environment}")]
        public async Task<IActionResult> GetMonitorStatusDashboard(
            MonitorEnvironment environment = MonitorEnvironment.Production)
        {
            var jwtToken = JwtToken;
            if (string.IsNullOrEmpty(jwtToken))
            {
                return BadRequest("Invalid Token");
            }

            var result = await _monitorService.GetMonitorStatusDashboard(jwtToken, environment);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves detailed status for the current monitor Agent - Admin only")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpGet("monitorAgentStatus")]
        public async Task<IActionResult> GetMonitorAgentStatus()
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied();
            }

            return Ok(
                $"Master Node: {GlobalVariables.MasterNode}, MonitorId: {GlobalVariables.NodeId}, HttpTasksList Count: {GlobalVariables.HttpTaskList?.Count()}, TcpTasksList Count: {GlobalVariables.TcpTaskList?.Count()}");
        }

        [SwaggerOperation(Summary = "Retrieves a List of items to be Monitored (admins get every monitor, users get their groups' monitors)")]
        [ProducesResponseType(typeof(IEnumerable<Domain.Entities.Monitor>), StatusCodes.Status200OK)]
        [HttpGet("monitorList")]
        public async Task<IActionResult> GetMonitorList()
        {
            var canSee = await GetMonitorVisibilityFilter();
            var result = await _monitorService.GetMonitorList();
            return Ok(result.Where(m => canSee(m.Id)));
        }

        [SwaggerOperation(Summary = "Retrieves a List of items to be Monitored, filtered by Tag")]
        [ProducesResponseType(typeof(IEnumerable<Domain.Entities.Monitor>), StatusCodes.Status200OK)]
        [HttpGet("monitorListByTag/{tag}")]
        public async Task<IActionResult> GetMonitorListByTag(string tag)
        {
            var canSee = await GetMonitorVisibilityFilter();
            var result = await _monitorService.GetMonitorListByTag(tag);
            return Ok(result.Where(m => m != null && canSee(m.Id)));
        }

        [SwaggerOperation(Summary = "Retrieves a List (string) of monitor Tags")]
        [ProducesResponseType(typeof(IEnumerable<string>), StatusCodes.Status200OK)]
        [HttpGet("monitorTagList")]
        public async Task<IActionResult> GetMonitorTagList()
        {
            if (await _monitorAccessService.IsAdmin(JwtToken))
            {
                return Ok(await _monitorService.GetMonitorTagList());
            }

            var canSee = await GetMonitorVisibilityFilter();
            var monitors = await _monitorService.GetMonitorList();
            var tags = monitors.Where(m => canSee(m.Id) && !string.IsNullOrEmpty(m.Tag))
                .Select(m => m.Tag)
                .Distinct();
            return Ok(tags);
        }

        [SwaggerOperation(Summary =
            "Retrieves a List of items to be Monitored by Monitor Group Ids (JWT Token required)")]
        [ProducesResponseType(typeof(IEnumerable<Domain.Entities.Monitor>), StatusCodes.Status200OK)]
        [HttpGet("monitorListByMonitorGroupIds/{environment}")]
        public async Task<IActionResult> GetMonitorListByMonitorGroupIds(
            MonitorEnvironment environment = MonitorEnvironment.Production)
        {
            var jwtToken = JwtToken;
            if (jwtToken == null)
            {
                return BadRequest("Invalid Token");
            }

            var result = await _monitorService.GetMonitorListByMonitorGroupIds(jwtToken, environment);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves a List of all Monitor Agents")]
        [ProducesResponseType(typeof(IEnumerable<MonitorAgent>), StatusCodes.Status200OK)]
        [HttpGet("allMonitorAgents")]
        public async Task<IActionResult> GetAllMonitorAgents()
        {
            var result = await _monitorAgentService.GetAllMonitorAgents();
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Create a new monitor Http")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("createMonitorHttp")]
        public async Task<IActionResult> CreateMonitorHttp([FromBody] MonitorHttp monitorHttp)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, monitorHttp.MonitorGroup))
            {
                return AccessDenied();
            }

            var monitorId = await _monitorService.CreateMonitorHttp(monitorHttp);
            await _monitorGroupService.AddMonitorToGroup(new MonitorGroupItems
            {
                MonitorId = monitorId,
                MonitorGroupId = monitorHttp.MonitorGroup
            });
            return Ok(monitorId);
        }

        [ExcludeFromCodeCoverage]
        [SwaggerOperation(Summary = "Clone a Monitor")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("clone/{id}")]
        public async Task<IActionResult> CloneMonitor(int id)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            var monitor = await _monitorService.GetMonitorById(id);
            monitor.Name += "-clone";

            if (monitor.MonitorHttpItem != null)
            {
                monitor.MonitorHttpItem.Name += "-clone";
                var monitorId = await _monitorService.CreateMonitorHttp(monitor.MonitorHttpItem);
                await _monitorGroupService.AddMonitorToGroup(new MonitorGroupItems
                {
                    MonitorId = monitorId,
                    MonitorGroupId = monitor.MonitorGroup
                });
            }
            else if (monitor.MonitorTcpItem != null)
            {
                monitor.MonitorTcpItem.Name += "-clone";
                var monitorId = await _monitorService.CreateMonitorTcp(monitor.MonitorTcpItem);
                await _monitorGroupService.AddMonitorToGroup(new MonitorGroupItems
                {
                    MonitorId = monitorId,
                    MonitorGroupId = monitor.MonitorGroup
                });
            }
            else if (monitor.MonitorK8sItem != null)
            {
                monitor.MonitorK8sItem.Name += "-clone";
                var monitorId = await _monitorService.CreateMonitorK8s(monitor.MonitorK8sItem);
                await _monitorGroupService.AddMonitorToGroup(new MonitorGroupItems
                {
                    MonitorId = monitorId,
                    MonitorGroupId = monitor.MonitorGroup
                });
            }
            else
            {
                return BadRequest();
            }

            return Ok();
        }

        [SwaggerOperation(Summary = "Update monitor Http")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("updateMonitorHttp")]
        public async Task<IActionResult> UpdateMonitorHttp([FromBody] MonitorHttp monitorHttp)
        {
            var monitorId = ResolveMonitorId(monitorHttp.Id, monitorHttp.MonitorId);
            if (monitorId == null)
            {
                return BadRequest(new Message("id and monitorId must refer to the same monitor"));
            }

            monitorHttp.Id = monitorHttp.MonitorId = monitorId.Value;

            var denied = await DenyUnlessCanUpdate(monitorHttp);
            if (denied != null)
            {
                return denied;
            }

            await _monitorService.UpdateMonitorHttp(monitorHttp);
            return Ok();
        }

        [SwaggerOperation(Summary = "Update monitor K8s")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("UpdateMonitorK8s")]
        public async Task<IActionResult> UpdateMonitorK8s([FromBody] MonitorK8s monitorK8S)
        {
            var monitorId = ResolveMonitorId(monitorK8S.Id, monitorK8S.MonitorId);
            if (monitorId == null)
            {
                return BadRequest(new Message("id and monitorId must refer to the same monitor"));
            }

            monitorK8S.Id = monitorK8S.MonitorId = monitorId.Value;

            var denied = await DenyUnlessCanUpdate(monitorK8S);
            if (denied != null)
            {
                return denied;
            }

            if (!string.IsNullOrEmpty(monitorK8S.KubeConfig))
            {
                var invalid = ValidateKubeConfig(monitorK8S.KubeConfig);
                if (invalid != null)
                {
                    return invalid;
                }
            }

            await _monitorService.UpdateMonitorK8s(monitorK8S);
            return Ok();
        }

        [SwaggerOperation(Summary = "Create a new monitor TCP")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("createMonitorTcp")]
        public async Task<IActionResult> CreateMonitorTcp([FromBody] MonitorTcp monitorTcp)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, monitorTcp.MonitorGroup))
            {
                return AccessDenied();
            }

            var monitorId = await _monitorService.CreateMonitorTcp(monitorTcp);
            await _monitorGroupService.AddMonitorToGroup(new MonitorGroupItems
            {
                MonitorId = monitorId,
                MonitorGroupId = monitorTcp.MonitorGroup
            });
            return Ok(monitorId);
        }

        [SwaggerOperation(Summary = "Create a new monitor K8S")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("createMonitorK8s")]
        public async Task<IActionResult> CreateMonitorK8s([FromBody] MonitorK8s monitorK8s)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, monitorK8s.MonitorGroup))
            {
                return AccessDenied();
            }

            var invalid = ValidateKubeConfig(monitorK8s.KubeConfig);
            if (invalid != null)
            {
                return invalid;
            }

            var monitorId = await _monitorService.CreateMonitorK8s(monitorK8s);
            await _monitorGroupService.AddMonitorToGroup(new MonitorGroupItems
            {
                MonitorId = monitorId,
                MonitorGroupId = monitorK8s.MonitorGroup
            });
            return Ok(monitorId);
        }

        [SwaggerOperation(Summary = "Update monitor TCP")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpPost("updateMonitorTcp")]
        public async Task<IActionResult> UpdateMonitorTcp([FromBody] MonitorTcp monitorTcp)
        {
            var monitorId = ResolveMonitorId(monitorTcp.Id, monitorTcp.MonitorId);
            if (monitorId == null)
            {
                return BadRequest(new Message("id and monitorId must refer to the same monitor"));
            }

            monitorTcp.Id = monitorTcp.MonitorId = monitorId.Value;

            var denied = await DenyUnlessCanUpdate(monitorTcp);
            if (denied != null)
            {
                return denied;
            }

            await _monitorService.UpdateMonitorTcp(monitorTcp);
            return Ok();
        }

        [SwaggerOperation(Summary = "Delete Monitor")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpDelete("deleteMonitor/{id}")]
        public async Task<IActionResult> DeleteMonitor(int id)
        {
            var jwtToken = JwtToken;

            if (!await _monitorAccessService.CanAccessMonitor(jwtToken, id))
            {
                return AccessDenied();
            }

            await _monitorService.DeleteMonitor(id, jwtToken);
            return Ok();
        }

        [SwaggerOperation(Summary = "Pause or resume the monitoring for the specified monitorId")]
        [HttpPut("pauseMonitor/{id}/{paused}")]
        public async Task<IActionResult> PauseMonitor(int id, bool paused)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, id))
            {
                return AccessDenied();
            }

            await _monitorService.PauseMonitor(id, paused);
            return Ok();
        }

        [SwaggerOperation(Summary = "Pause or resume the monitoring for the specified Monitor Group Id")]
        [HttpPut("pauseMonitorByGroupId/{groupId}/{paused}")]
        public async Task<IActionResult> PauseMonitorByGroupId(int groupId, bool paused)
        {
            if (!await _monitorAccessService.CanAccessGroup(JwtToken, groupId))
            {
                return AccessDenied();
            }

            await _monitorService.PauseMonitorByGroupId(groupId, paused);
            return Ok();
        }

        [SwaggerOperation(Summary = "Retrieves Failure Count")]
        [ProducesResponseType(typeof(IEnumerable<MonitorAgent>), StatusCodes.Status200OK)]
        [HttpGet("getMonitorFailureCount/{days}")]
        public async Task<IActionResult> GetMonitorFailureCount(int days)
        {
            var canSee = await GetMonitorVisibilityFilter();
            var result = await _monitorService.GetMonitorFailureCount(days);
            return Ok(result.Where(x => canSee(x.MonitorId)));
        }

        [SwaggerOperation(Summary = "Retrieves monitor http by monitorId")]
        [ProducesResponseType(typeof(MonitorHttp), StatusCodes.Status200OK)]
        [HttpGet("getMonitorHttpByMonitorId/{monitorId}")]
        public async Task<IActionResult> GetMonitorHttpByMonitorId(int monitorId)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, monitorId))
            {
                return AccessDenied();
            }

            var result = await _monitorService.GetHttpMonitorByMonitorId(monitorId);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves monitor tcp by monitorId")]
        [ProducesResponseType(typeof(MonitorTcp), StatusCodes.Status200OK)]
        [HttpGet("getMonitorTcpByMonitorId/{monitorId}")]
        public async Task<IActionResult> GetMonitorTcpByMonitorId(int monitorId)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, monitorId))
            {
                return AccessDenied();
            }

            var result = await _monitorService.GetTcpMonitorByMonitorId(monitorId);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Retrieves monitor tcp by monitorId")]
        [ProducesResponseType(typeof(MonitorTcp), StatusCodes.Status200OK)]
        [HttpGet("getMonitorK8sByMonitorId/{monitorId}")]
        public async Task<IActionResult> getMonitorK8sByMonitorId(int monitorId)
        {
            if (!await _monitorAccessService.CanAccessMonitor(JwtToken, monitorId))
            {
                return AccessDenied();
            }

            var result = await _monitorService.GetK8sMonitorByMonitorId(monitorId);
            return Ok(result);
        }

        [SwaggerOperation(Summary = "Monitor Count")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [HttpGet("GetMonitorCount")]
        public async Task<IActionResult> GetMonitorCount()
        {
            var canSee = await GetMonitorVisibilityFilter();
            var monitorList = await _monitorService.GetMonitorList();
            return Ok(monitorList.Count(m => canSee(m.Id)));
        }

        [SwaggerOperation(Summary = "Monitor Backup Json")]
        [ProducesResponseType(typeof(File), StatusCodes.Status200OK)]
        [HttpGet("GetMonitorJsonBackup")]
        public async Task<IActionResult> GetMonitorBackupJson()
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied();
            }

            var json = await _monitorService.GetMonitorBackupJson();
            var byteArray = Encoding.UTF8.GetBytes(json);

            return File(byteArray, "application/json", "MonitorBackup.json");
        }

        [SwaggerOperation(Summary = "UploadMonitor Backup Json")]
        [ProducesResponseType(typeof(File), StatusCodes.Status200OK)]
        [HttpPost("UploadMonitorJsonBackup")]
        public async Task<IActionResult> UploadMonitorJsonBackup(IFormFile? file)
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied();
            }

            if (file == null || file.Length == 0)
                return BadRequest("Upload a valid JSON file.");

            MonitorBackup? data;

            using (var stream = new StreamReader(file.OpenReadStream()))
            {
                var json = await stream.ReadToEndAsync();
                data = JsonConvert.DeserializeObject<MonitorBackup>(json);
            }

            if (data == null)
            {
                return BadRequest("Invalid file/format");
            }

            await _monitorService.UploadMonitorJsonBackup(data);

            return Ok();
        }

        [SwaggerOperation(Summary = "Enable or disable monitor execution (system maintenance mode) - Admin only")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [HttpPut("setMonitorExecutionDisabled/{disabled}")]
        public async Task<IActionResult> SetMonitorExecutionDisabled(bool disabled)
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied("This user is not authorized to do this operation. Admin access required.");
            }

            await _systemConfigurationRepository.UpsertSystemConfiguration(
                "MonitorExecutionDisabled", 
                disabled.ToString().ToLower(),
                "When enabled, all monitor runners (HTTP, TCP, K8s) will be disabled. Used for system maintenance."
            );

            return Ok(new { message = $"Monitor execution has been {(disabled ? "disabled" : "enabled")}" });
        }

        [SwaggerOperation(Summary = "Get monitor execution status (shown to every user in the top bar)")]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [HttpGet("getMonitorExecutionStatus")]
        public async Task<IActionResult> GetMonitorExecutionStatus()
        {
            var isDisabled = await _systemConfigurationRepository.IsMonitorExecutionDisabled();
            var (startUtc, endUtc) = await _systemConfigurationRepository.GetMaintenanceWindow();
            var isInMaintenanceWindow = await _systemConfigurationRepository.IsWithinMaintenanceWindow();
            
            return Ok(new 
            { 
                isDisabled, 
                isInMaintenanceWindow,
                maintenanceWindow = new { startUtc, endUtc },
                message = isDisabled ? "Monitor execution is disabled" : "Monitor execution is enabled" 
            });
        }

        [SwaggerOperation(Summary = "Set maintenance window (start and end datetime in UTC) - Admin only")]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [HttpPut("setMaintenanceWindow")]
        public async Task<IActionResult> SetMaintenanceWindow([FromBody] MaintenanceWindowRequest request)
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied("This user is not authorized to do this operation. Admin access required.");
            }

            try
            {
                // Convert to UTC if timezone info is provided, otherwise assume UTC
                DateTime? startUtc = request.StartUtc.HasValue 
                    ? request.StartUtc.Value.ToUniversalTime() 
                    : null;
                DateTime? endUtc = request.EndUtc.HasValue 
                    ? request.EndUtc.Value.ToUniversalTime() 
                    : null;

                await _systemConfigurationRepository.SetMaintenanceWindow(startUtc, endUtc);
                
                if (startUtc.HasValue && endUtc.HasValue)
                {
                    return Ok(new { 
                        message = $"Maintenance window set from {startUtc:yyyy-MM-dd HH:mm:ss} UTC to {endUtc:yyyy-MM-dd HH:mm:ss} UTC",
                        startUtc,
                        endUtc
                    });
                }
                else
                {
                    return Ok(new { message = "Maintenance window cleared" });
                }
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new Message(ex.Message));
            }
        }

        [SwaggerOperation(Summary = "Get maintenance window - Admin only")]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [HttpGet("getMaintenanceWindow")]
        public async Task<IActionResult> GetMaintenanceWindow()
        {
            if (!await _monitorAccessService.IsAdmin(JwtToken))
            {
                return AccessDenied("This user is not authorized to do this operation. Admin access required.");
            }

            var (startUtc, endUtc) = await _systemConfigurationRepository.GetMaintenanceWindow();
            var isInMaintenanceWindow = await _systemConfigurationRepository.IsWithinMaintenanceWindow();
            
            return Ok(new 
            { 
                startUtc, 
                endUtc,
                isInMaintenanceWindow,
                message = isInMaintenanceWindow 
                    ? $"Currently in maintenance window (until {endUtc:yyyy-MM-dd HH:mm:ss} UTC)"
                    : startUtc.HasValue && endUtc.HasValue
                        ? $"Maintenance window scheduled: {startUtc:yyyy-MM-dd HH:mm:ss} UTC to {endUtc:yyyy-MM-dd HH:mm:ss} UTC"
                        : "No maintenance window set"
            });
        }

        /// <summary>
        /// The update payloads carry both Monitor.Id and the subtype's MonitorId, and the repository writes by
        /// MonitorId. Authorizing one and writing the other let callers edit monitors they don't own.
        /// </summary>
        private static int? ResolveMonitorId(int id, int monitorId)
        {
            if (id > 0 && monitorId > 0 && id != monitorId)
            {
                return null;
            }

            var resolved = id > 0 ? id : monitorId;
            return resolved > 0 ? resolved : null;
        }

        private async Task<IActionResult?> DenyUnlessCanUpdate(Domain.Entities.Monitor monitor)
        {
            var jwtToken = JwtToken;
            if (!await _monitorAccessService.CanAccessMonitor(jwtToken, monitor.Id))
            {
                return AccessDenied();
            }

            if (monitor.MonitorGroup > 0 && !await _monitorAccessService.CanAccessGroup(jwtToken, monitor.MonitorGroup))
            {
                return AccessDenied();
            }

            return null;
        }

        private IActionResult? ValidateKubeConfig(string? kubeConfig)
        {
            try
            {
                KubeConfigValidator.Parse(kubeConfig);
                return null;
            }
            catch (InvalidKubeConfigException ex)
            {
                return BadRequest(new Message(ex.Message));
            }
        }

        private async Task<Func<int, bool>> GetMonitorVisibilityFilter()
        {
            var jwtToken = JwtToken;
            if (await _monitorAccessService.IsAdmin(jwtToken))
            {
                return _ => true;
            }

            var monitorIds = await _monitorAccessService.GetAccessibleMonitorIds(jwtToken);
            return monitorIds.Contains;
        }
    }

    public class MaintenanceWindowRequest
    {
        public DateTime? StartUtc { get; set; }
        public DateTime? EndUtc { get; set; }
    }
}
