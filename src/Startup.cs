using System;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WindowsCentered
{
    /// <summary>
    /// "Run at startup" as a Task Scheduler logon task for the current user. Unlike the registry
    /// Run key, a task can start the app as administrator at sign-in without a UAC prompt
    /// (Windows silently skips Run-key entries that need elevation).
    /// </summary>
    /// <remarks>
    /// Task Scheduler is used through its COM automation interface with plain late-bound calls.
    /// C# "dynamic" would be shorter, but it loads the dynamic language runtime and compiles call
    /// sites at run time, which costs several megabytes of memory for an app that idles in the tray.
    /// </remarks>
    internal static class Startup
    {
        /// <summary>Passed by the logon task so the app knows not to show its welcome message.</summary>
        public const string LaunchArgument = "--startup";

        private const int TASK_CREATE_OR_UPDATE = 6;
        private const int TASK_LOGON_INTERACTIVE_TOKEN = 3;

        // Earlier builds used this registry value; it is removed whenever startup is changed.
        private const string LegacyRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string LegacyRunValue = "Windows-Centered";

        /// <summary>One task per Windows user, named like OneDrive's per-user tasks.</summary>
        private static string TaskName
        {
            get { return "Windows-Centered-" + CurrentUserSid; }
        }

        private static string CurrentUserSid
        {
            get
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    return identity.User.Value;
                }
            }
        }

        /// <summary>True if the logon task exists, is enabled and starts this copy of the exe.</summary>
        public static bool IsEnabled
        {
            get
            {
                object task = FindTask();
                return task != null && (bool)Get(task, "Enabled") && PathMatches(task);
            }
        }

        /// <summary>
        /// If the task exists but starts another location (the exe was moved or replaced),
        /// points it at this copy so startup keeps working.
        /// </summary>
        public static void UpdatePathIfMoved()
        {
            object task = FindTask();
            if (task != null && !PathMatches(task))
            {
                Register();
            }
        }

        /// <summary>Throws UnauthorizedAccessException, IOException or COMException on failure.</summary>
        public static void SetEnabled(bool enabled)
        {
            RemoveLegacyRunEntry();
            if (enabled)
            {
                Register();
            }
            else if (FindTask() != null)
            {
                Call(RootFolder(), "DeleteTask", TaskName, 0);
            }
        }

        public static bool IsElevated()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        private static void Register()
        {
            Call(RootFolder(), "RegisterTask", TaskName, BuildTaskXml(), TASK_CREATE_OR_UPDATE, null, null, TASK_LOGON_INTERACTIVE_TOKEN, null);
        }

        private static string BuildTaskXml()
        {
            string sid = CurrentUserSid;

            // Elevated: start as administrator at sign-in. Standard accounts can't do that, so the
            // task starts the app normally for them.
            string runLevel = IsElevated() ? "HighestAvailable" : "LeastPrivilege";

            return
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Author>Marshmallow.Projects</Author>\r\n" +
                "    <Description>Starts Windows-Centered when you sign in. Turn this off from the Windows-Centered tray icon.</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers>\r\n" +
                "    <LogonTrigger>\r\n" +
                "      <Enabled>true</Enabled>\r\n" +
                "      <UserId>" + sid + "</UserId>\r\n" +
                "    </LogonTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <UserId>" + sid + "</UserId>\r\n" +
                "      <LogonType>InteractiveToken</LogonType>\r\n" +
                "      <RunLevel>" + runLevel + "</RunLevel>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>5</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>" + SecurityElement.Escape(Application.ExecutablePath) + "</Command>\r\n" +
                "      <Arguments>" + LaunchArgument + "</Arguments>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>\r\n";
        }

        private static bool PathMatches(object task)
        {
            object actions = Get(Get(task, "Definition"), "Actions");
            if ((int)Get(actions, "Count") < 1)
            {
                return false;
            }

            string path = ((Get(Get(actions, "Item", 1), "Path") as string) ?? string.Empty).Trim('"');
            return string.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }

        private static object FindTask()
        {
            try
            {
                return Call(RootFolder(), "GetTask", TaskName);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (COMException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static object RootFolder()
        {
            object service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            Call(service, "Connect");
            return Call(service, "GetFolder", "\\");
        }

        private static object Call(object target, string method, params object[] args)
        {
            return Invoke(target, method, BindingFlags.InvokeMethod, args);
        }

        private static object Get(object target, string property, params object[] args)
        {
            return Invoke(target, property, BindingFlags.GetProperty, args);
        }

        /// <summary>A late-bound COM call that rethrows the COM error itself rather than a reflection wrapper.</summary>
        private static object Invoke(object target, string name, BindingFlags kind, object[] args)
        {
            try
            {
                return target.GetType().InvokeMember(name, kind, null, target, args);
            }
            catch (TargetInvocationException ex)
            {
                if (ex.InnerException != null)
                {
                    ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                }

                throw;
            }
        }

        private static void RemoveLegacyRunEntry()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(LegacyRunKeyPath, true))
            {
                if (key != null)
                {
                    key.DeleteValue(LegacyRunValue, false);
                }
            }
        }
    }
}
