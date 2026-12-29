// Instalador y desinstalador. Por usuario, sin permisos de administrador. Con PAQUETE lleva el programa dentro.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

#if PAQUETE
[assembly: AssemblyTitle("Instalador de Diario de Tarkov")]
#else
[assembly: AssemblyTitle("Desinstalar Diario de Tarkov")]
#endif
[assembly: AssemblyProduct("Diario de Tarkov")]
[assembly: AssemblyCompany("f4r4on")]
[assembly: AssemblyDescription("Diario personal para Escape From Tarkov")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

static class Inst {
  const string Nombre = "Diario de Tarkov", Exe = "DiarioTarkov.exe", Lista = "instalado.txt", Clave = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DiarioDeTarkov";
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  static string dir; static bool callado;
  static string Local(string n) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), n); }
  static string Escritorio { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Nombre + ".lnk"); } }
  static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Nombre + ".lnk"); } }
  static string Datos { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Nombre); } }

  [STAThread]
  static int Main(string[] args) {
    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
    callado = args.Contains("/silencioso");
    var a = args.FirstOrDefault(x => x.StartsWith("/dir="));
    try {
#if PAQUETE
      dir = a != null ? Path.GetFullPath(a.Substring(5)) : Path.Combine(Local("Programs"), Nombre);
      if (!callado) { Application.Run(new VentanaInst()); return 0; }
      Instalar(!args.Contains("/sinescritorio")); return 0;
#else
      if (a == null) {
        if (!callado && MessageBox.Show("¿Quieres desinstalar Diario de Tarkov?\n\nTus datos no se borran. Se quedan en:\n" + Datos, Nombre, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
        /* se copia fuera para poder borrar su propia carpeta */
        string t = Path.Combine(Path.GetTempPath(), "desinstalar-diario-" + Guid.NewGuid().ToString("N") + ".exe");
        File.Copy(Application.ExecutablePath, t);
        var p = Process.Start(new ProcessStartInfo(t, "\"/dir=" + Application.StartupPath + "\"" + (callado ? " /silencioso" : "")) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        return 0;
      }
      dir = Path.GetFullPath(a.Substring(5)); Thread.Sleep(600);
      Desinstalar();
      if (!callado) MessageBox.Show("Diario de Tarkov se ha desinstalado.\n\nTus datos siguen en:\n" + Datos, Nombre, MessageBoxButtons.OK, MessageBoxIcon.Information);
      return 0;
#endif
    } catch (Exception e) {
      if (!callado) MessageBox.Show(e.Message, Nombre, MessageBoxButtons.OK, MessageBoxIcon.Error); else Console.Error.WriteLine(e);
      return 2;
    }
  }
  /* pide al programa que guarde y se cierre */
  static void CerrarPrograma() {
    Func<bool> abierto = delegate { Mutex m; if (!Mutex.TryOpenExisting("DiarioDeTarkov", out m)) return false; m.Dispose(); return true; };
    if (!abierto()) return;
    PostMessage((IntPtr)0xffff, RegisterWindowMessage("DiarioDeTarkov.Cerrar"), IntPtr.Zero, IntPtr.Zero);
    for (int i = 0; i < 60 && abierto(); i++) Thread.Sleep(250);
    if (abierto()) throw new Exception("Diario de Tarkov sigue abierto. Ciérralo y vuelve a intentarlo.");
    Thread.Sleep(800);
  }
  static string[] Anteriores() { string f = Path.Combine(dir, Lista); return File.Exists(f) ? File.ReadAllLines(f) : new string[0]; }
  static string Dentro(string rel) {
    string f = Path.GetFullPath(Path.Combine(dir, rel));
    if (!f.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new Exception("Ruta no válida: " + rel);
    return f;
  }
  static void Borrar(string f) { for (int i = 0; ; i++) try { if (File.Exists(f)) File.Delete(f); return; } catch (Exception) { if (i > 12) throw; Thread.Sleep(250); } }
  static void QuitarVacias() {
    if (!Directory.Exists(dir)) return;
    foreach (var d in Directory.GetDirectories(dir, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length).Concat(new[] { dir })) if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
  }
#if PAQUETE
  internal static void Instalar(bool escritorio) {
    CerrarPrograma();
    Directory.CreateDirectory(dir); var antes = Anteriores(); var ahora = new List<string>(); long tam = 0;
    using (var z = new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("paquete.zip"))) {
      foreach (var e in z.Entries) {
        if (e.Name == "") continue;
        string rel = e.FullName.Replace('/', '\\'), f = Dentro(rel);
        Directory.CreateDirectory(Path.GetDirectoryName(f)); Borrar(f); e.ExtractToFile(f, true); ahora.Add(rel); tam += e.Length;
      }
    }
    foreach (var v in antes.Except(ahora, StringComparer.OrdinalIgnoreCase)) Borrar(Dentro(v));
    File.WriteAllLines(Path.Combine(dir, Lista), ahora);
    Acceso(Menu); if (escritorio) Acceso(Escritorio);
    using (var k = Registry.CurrentUser.CreateSubKey(Clave)) {
      k.SetValue("DisplayName", Nombre); k.SetValue("Publisher", "f4r4on"); k.SetValue("DisplayVersion", "1.0.0"); k.SetValue("DisplayIcon", Path.Combine(dir, Exe)); k.SetValue("InstallLocation", dir);
      k.SetValue("UninstallString", "\"" + Path.Combine(dir, "Desinstalar.exe") + "\""); k.SetValue("QuietUninstallString", "\"" + Path.Combine(dir, "Desinstalar.exe") + "\" /silencioso");
      k.SetValue("EstimatedSize", (int)(tam / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }
  }
  static void Acceso(string lnk) {
    var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t), s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
    Action<string, object> p = (n, v) => s.GetType().InvokeMember(n, BindingFlags.SetProperty, null, s, new[] { v });
    p("TargetPath", Path.Combine(dir, Exe)); p("WorkingDirectory", dir); p("Description", "Tu diario de Escape From Tarkov"); s.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
  }
  internal static string Carpeta { get { return dir; } }
  internal static string CarpetaDatos { get { return Datos; } }
  internal static void Abrir() { Process.Start(new ProcessStartInfo(Path.Combine(dir, Exe)) { WorkingDirectory = dir }); }
  internal static bool Actualiza { get { return File.Exists(Path.Combine(dir, Exe)); } }
#else
  static void Desinstalar() {
    var l = Anteriores(); if (l.Length == 0) throw new Exception("No se encuentra la instalación en " + dir);
    CerrarPrograma();
    foreach (var f in l) Borrar(Dentro(f));
    Borrar(Path.Combine(dir, Lista)); QuitarVacias();
    foreach (var a in new[] { Menu, Escritorio }) if (File.Exists(a) && Destino(a).StartsWith(dir, StringComparison.OrdinalIgnoreCase)) File.Delete(a);
    Registry.CurrentUser.DeleteSubKeyTree(Clave, false);
    /* cache del motor web: solo su carpeta, los datos estan en Documentos */
    string c = Path.Combine(Local(Nombre), "EBWebView"); if (Directory.Exists(c)) try { Directory.Delete(c, true); if (!Directory.EnumerateFileSystemEntries(Local(Nombre)).Any()) Directory.Delete(Local(Nombre)); } catch (Exception) { }
  }
  static string Destino(string lnk) {
    var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t), s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
    return (string)s.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, s, null);
  }
#endif
}

#if PAQUETE
class VentanaInst : Form {
  public VentanaInst() {
    Text = "Instalar Diario de Tarkov"; Font = new Font("Segoe UI", 10); AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
    FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(520, 300);
    BackColor = Color.FromArgb(20, 27, 29); ForeColor = Color.FromArgb(226, 232, 228); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    bool act = Inst.Actualiza;
    var t = new Label { Text = "Diario de Tarkov", Font = new Font("Segoe UI", 18, FontStyle.Bold), AutoSize = true, Location = new Point(24, 20) };
    var d = new Label { Text = (act ? "Se actualizará el programa. Tus datos no se tocan.\n\n" : "Se instalará solo para tu usuario, sin permisos de administrador.\n\n") + "Programa: " + Inst.Carpeta + "\n\nTus datos: " + Inst.CarpetaDatos, Location = new Point(26, 66), Size = new Size(470, 128) };
    var c = new CheckBox { Text = "Crear acceso directo en el escritorio", Checked = true, AutoSize = true, Location = new Point(28, 200) };
    var ok = new Button { Text = act ? "Actualizar" : "Instalar", Size = new Size(120, 36), Location = new Point(376, 244), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(91, 184, 214), ForeColor = Color.FromArgb(7, 18, 22) };
    var no = new Button { Text = "Cancelar", Size = new Size(110, 36), Location = new Point(256, 244), FlatStyle = FlatStyle.Flat };
    bool hecho = false;
    no.Click += delegate { Close(); };
    ok.Click += delegate {
      if (hecho) { Inst.Abrir(); Close(); return; }
      ok.Enabled = no.Enabled = c.Enabled = false; d.Text = "Instalando..."; Refresh();
      try { Inst.Instalar(c.Checked); hecho = true; d.Text = "Listo. Ábrelo desde el escritorio o el menú Inicio antes de jugar.\n\nPara quitarlo, ve a Configuración, Aplicaciones."; c.Visible = false; ok.Text = "Abrir"; no.Text = "Cerrar"; }
      catch (Exception e) { d.Text = "No se ha podido instalar.\n\n" + e.Message; ok.Text = "Reintentar"; }
      ok.Enabled = no.Enabled = c.Enabled = true;
    };
    Controls.AddRange(new Control[] { t, d, c, ok, no }); AcceptButton = ok; CancelButton = no;
  }
}
#endif
