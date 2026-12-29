using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Screenbook
{
    // The StartupTask of a Store package (Windows.ApplicationModel.StartupTask), called through reflection
    // for the same reason as the text recognition in Ocr.cs.
    static class StoreStartup
    {
        const string TaskId = "ScreenbookStartup"; // as in packaging\AppxManifest.xml
        const string TypeName = "Windows.ApplicationModel.StartupTask";
        const int TimeoutMs = 3000;

        // Values of Windows.ApplicationModel.StartupTaskState.
        public enum State { Unknown = -1, Disabled = 0, DisabledByUser = 1, Enabled = 2, DisabledByPolicy = 3, EnabledByPolicy = 4 }

        public static bool IsOn(State state) { return state == State.Enabled || state == State.EnabledByPolicy; }

        // After the user switched it off in Windows (or a policy decides), only Windows can change it.
        public static bool IsLocked(State state) { return state != State.Disabled && state != State.Enabled; }

        public static State Read()
        {
            return Run("Reading the startup task", task => StateOf(task));
        }

        // Returns the state afterwards, which can differ from what was asked for.
        public static State Set(bool enabled)
        {
            return Run("Changing the startup task", task =>
            {
                State state = StateOf(task);
                if (IsLocked(state) || IsOn(state) == enabled) return state;
                Type type = task.GetType();
                if (enabled)
                    Await(type.GetMethod("RequestEnableAsync").Invoke(task, null), type.GetProperty("State").PropertyType);
                else
                    type.GetMethod("Disable").Invoke(task, null);
                return StateOf(task);
            });
        }

        // On a pool thread with a time limit, so the tray menu never hangs on Windows.
        static State Run(string context, Func<object, State> work)
        {
            if (!Packaging.IsPackaged) return State.Unknown;
            try
            {
                var job = Task.Run(() =>
                {
                    Type type = Type.GetType(TypeName + ", Windows.ApplicationModel, ContentType=WindowsRuntime", true);
                    return work(Await(type.GetMethod("GetAsync").Invoke(null, new object[] { TaskId }), type));
                });
                if (job.Wait(TimeoutMs)) return job.Result;
                throw new TimeoutException("No answer from Windows");
            }
            catch (Exception ex)
            {
                Errors.Log(ex, context);
                return State.Unknown;
            }
        }

        static State StateOf(object task)
        {
            return (State)Convert.ToInt32(task.GetType().GetProperty("State").GetValue(task, null));
        }

        static object Await(object operation, Type resultType)
        {
            var ext = Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, " +
                "Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089", true);
            MethodInfo asTask = ext.GetMethods().First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 &&
                m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            var task = (Task)asTask.MakeGenericMethod(resultType).Invoke(null, new[] { operation });
            task.Wait();
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }
    }
}
