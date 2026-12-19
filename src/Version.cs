// The one place to change the version number. It shows in the control panel, the log and the file's properties.
using System.Reflection;

[assembly: AssemblyTitle("Ctrl\u00B2")]
[assembly: AssemblyProduct("Ctrl\u00B2")]
[assembly: AssemblyDescription("Talk to Claude from any program. Unofficial.")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]
[assembly: AssemblyInformationalVersion("1.2.0")]

static class AppVersion { public static readonly string Text = typeof(AppVersion).Assembly.GetName().Version.ToString(3); }