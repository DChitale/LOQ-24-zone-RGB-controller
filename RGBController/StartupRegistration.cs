using System.Security.Principal;
using Microsoft.Win32;

namespace RGBController;

internal static class StartupRegistration
{
    private const string TaskName = "LOQ RGB Controller";
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const int FileNotFound = unchecked((int)0x80070002);
    private const int PathNotFound = unchecked((int)0x80070003);
    private const int TaskCreateOrUpdate = 6;
    private const int TaskLogonInteractiveToken = 3;
    private const int TaskTriggerLogon = 9;
    private const int TaskActionExec = 0;
    private const int TaskRunLevelHighest = 1;
    private const int TaskInstancesIgnoreNew = 2;

    private static dynamic Connect()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service")
            ?? throw new InvalidOperationException("Windows Task Scheduler is unavailable.");
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        return service;
    }

    private static bool HasTask(dynamic folder)
    {
        try
        {
            dynamic task = folder.GetTask(TaskName);
            return task.Enabled;
        }
        catch (Exception ex) when (ex.HResult is FileNotFound or PathNotFound)
        {
            return false;
        }
    }

    private static bool HasLegacyEntry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(TaskName) is string;
    }

    public static bool IsEnabled()
    {
        dynamic service = Connect();
        return HasTask(service.GetFolder(@"\")) || HasLegacyEntry();
    }

    public static void MigrateLegacyEntry()
    {
        if (HasLegacyEntry()) SetEnabled(true);
    }

    public static void SetEnabled(bool enable)
    {
        dynamic service = Connect();
        dynamic folder = service.GetFolder(@"\");
        if (enable)
        {
            using var identity = WindowsIdentity.GetCurrent();
            string sid = identity.User?.Value ?? throw new InvalidOperationException("Windows could not identify the current user.");
            string executable = Environment.ProcessPath ?? throw new InvalidOperationException("Windows could not locate the app.");
            dynamic task = CreateDefinition(service, sid, executable);
            folder.RegisterTaskDefinition(TaskName, task, TaskCreateOrUpdate, sid, null, TaskLogonInteractiveToken, null);
        }
        else
        {
            try { folder.DeleteTask(TaskName, 0); }
            catch (Exception ex) when (ex.HResult is FileNotFound or PathNotFound) { }
        }

        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(TaskName, throwOnMissingValue: false);
    }

    private static object CreateDefinition(dynamic service, string sid, string executable)
    {
        dynamic task = service.NewTask(0);
        task.RegistrationInfo.Description = "Launch LOQ RGB Controller minimized at sign-in.";
        task.Principal.UserId = sid;
        task.Principal.LogonType = TaskLogonInteractiveToken;
        task.Principal.RunLevel = TaskRunLevelHighest;
        task.Settings.DisallowStartIfOnBatteries = false;
        task.Settings.StopIfGoingOnBatteries = false;
        task.Settings.ExecutionTimeLimit = "PT0S";
        task.Settings.MultipleInstances = TaskInstancesIgnoreNew;
        dynamic logon = task.Triggers.Create(TaskTriggerLogon);
        logon.UserId = sid;
        dynamic action = task.Actions.Create(TaskActionExec);
        action.Path = executable;
        action.Arguments = "--minimized";
        return task;
    }
}
