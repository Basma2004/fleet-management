namespace Fleet.Shared.Auth;

/// <summary>
/// Standard role names used across all fleet microservices.
/// </summary>
public static class Roles
{
    public const string SystemAdmin = "SystemAdmin";
    public const string CompanyAdmin = "CompanyAdmin";
    public const string FleetManager = "FleetManager";
    public const string MaintenanceManager = "MaintenanceManager";
    public const string Dispatcher = "Dispatcher";
    public const string MaintenancePlanner = "MaintenancePlanner";
    public const string ComplianceOfficer = "ComplianceOfficer";
    public const string Driver = "Driver";
}

/// <summary>
/// Predefined authorization policy names used in [Authorize(Policy = ...)] attributes.
/// </summary>
public static class Policies
{
    // Permission-based policies (source of truth for RBAC matrix)
    public const string ViewLiveMap = "ViewLiveMap";
    public const string ReviewAlerts = "ReviewAlerts";
    public const string ManageVehiclesAndDrivers = "ManageVehiclesAndDrivers";
    public const string LogMaintenance = "LogMaintenance";
    public const string ManageUsersAndRoles = "ManageUsersAndRoles";
    public const string ViewAuditLogs = "ViewAuditLogs";
    public const string ManageCompanies = "ManageCompanies";

    // Legacy role-based policy names kept for backwards compatibility
    public const string RequireSystemAdmin = "RequireSystemAdmin";
    public const string RequireCompanyAdmin = "RequireCompanyAdmin";
    public const string RequireFleetManager = "RequireFleetManager";
    public const string RequireDispatcher = "RequireDispatcher";
    public const string RequireMaintenancePlanner = "RequireMaintenancePlanner";
    public const string RequireComplianceOfficer = "RequireComplianceOfficer";
    public const string RequireFleetAccess = "RequireFleetAccess";
}
