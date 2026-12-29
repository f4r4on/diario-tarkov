// Diario de Tarkov: ventana WebView2 que muestra web\index.html y guarda en archivos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("Diario de Tarkov")]
[assembly: AssemblyProduct("Diario de Tarkov")]
[assembly: AssemblyCompany("f4r4on")]
[assembly: AssemblyDescription("Diario personal para Escape From Tarkov")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

static class Programa {
  public static uint MsgMostrar, MsgCerrar;
  [STAThread]
  static void Main(string[] args) {
    string datos = null, cache = null;
    foreach (var a in args) {
      if (a.StartsWith("--datos=")) datos = a.Substring(8);
      if (a.StartsWith("--cache=")) cache = a.Substring(8);
    }
    string suf = datos == null ? "" : "." + datos.ToLowerInvariant().GetHashCode().ToString("x");
    datos = datos ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Diario de Tarkov");
    cache = cache ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Diario de Tarkov");
    MsgMostrar = Win.RegisterWindowMessage("DiarioDeTarkov.Mostrar" + suf);
    MsgCerrar = Win.RegisterWindowMessage("DiarioDeTarkov.Cerrar" + suf);
    bool nuevo;
    using (var m = new Mutex(true, "DiarioDeTarkov" + suf, out nuevo)) {
      if (!nuevo) { Win.AllowSetForegroundWindow(-1); Win.PostMessage((IntPtr)0xffff, MsgMostrar, IntPtr.Zero, IntPtr.Zero); return; }
      Application.EnableVisualStyles();
      Application.SetCompatibleTextRenderingDefault(false);
      Application.Run(new Ventana(datos, cache));
      GC.KeepAlive(m);
    }
  }
}

static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  public delegate void WinEvent(IntPtr h, uint ev, IntPtr w, int o, int c, uint th, uint t);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEvent f, uint p, uint t, uint fl);
  [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
  [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
  [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr h);
}

/* ---------- datos en disco ---------- */
[ComVisible(true)]
[ClassInterface(ClassInterfaceType.AutoDual)]
public class Almacen {
  readonly string dir, datos, previo, dirCopias, ini;
  readonly Dictionary<string, string> cfg = new Dictionary<string, string> {
    { "guardar", "ya" }, { "copias", "dia" }, { "conservar", "30" }, { "fondo", "si" }, { "ventana", "" } };
  static readonly Dictionary<string, string[]> validos = new Dictionary<string, string[]> {
    { "guardar", new[] { "ya", "1", "5", "15", "manual" } }, { "copias", new[] { "dia", "sesion", "no" } },
    { "conservar", new[] { "10", "30", "90" } }, { "fondo", new[] { "si", "no" } } };
  readonly System.Windows.Forms.Timer reloj = new System.Windows.Forms.Timer();
  string enDisco, pendiente, error = "";
  DateTime ultimo;
  bool bloqueado, copiaSesion;
  internal Action<string> Avisar = delegate { };
  static readonly Encoding U8 = new UTF8Encoding(false);

  internal Almacen(string d) {
    dir = d; datos = Path.Combine(d, "datos.json"); previo = Path.Combine(d, "datos.anterior.json");
    dirCopias = Path.Combine(d, "copias"); ini = Path.Combine(d, "ajustes.ini");
    try {
      foreach (var l in File.ReadAllLines(ini)) {
        int i = l.IndexOf('='); if (i < 1) continue;
        string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
        if (cfg.ContainsKey(k) && (!validos.ContainsKey(k) || validos[k].Contains(v))) cfg[k] = v;
      }
    } catch (IOException) { } catch (UnauthorizedAccessException) { }
    reloj.Tick += delegate { reloj.Stop(); Escribir(); };
  }
  internal string Cfg(string k) { return cfg[k]; }
  internal bool Manual { get { return cfg["guardar"] == "manual"; } }
  internal bool Pendiente { get { return pendiente != null; } }
  internal string Error { get { return error; } }

  /* lo que lee la pagina al arrancar. "!" delante significa que no se puede leer y no hay que guardar encima */
  public string Load() {
    if (pendiente != null) return pendiente;
    try {
      string f = File.Exists(datos) ? datos : File.Exists(previo) ? previo : null;
      if (f == null) return "";
      string t = File.ReadAllText(f, U8);
      if (f == datos) { enDisco = t; ultimo = File.GetLastWriteTime(f); }
      bloqueado = false; return t.Length == 0 ? "vacio" : t;
    } catch (Exception e) { bloqueado = true; return "!" + e.Message; }
  }
  /* datos.json no se entiende: se aparta sin borrarlo y se usa el guardado anterior */
  public string LoadPrev() {
    try {
      if (File.Exists(datos)) File.Move(datos, Path.Combine(dir, "datos.danado-" + Sello() + ".json"));
      enDisco = null;
      return File.Exists(previo) ? File.ReadAllText(previo, U8) : "";
    } catch (Exception e) { bloqueado = true; return "!" + e.Message; }
  }
  public string Stage(string json) {
    if (bloqueado) return "bloqueado";
    if (json == (pendiente ?? enDisco)) return "";
    if (json == enDisco) { pendiente = null; reloj.Stop(); error = ""; }
    else { pendiente = json; Programar(); }
    Estado(); return "";
  }
  void Programar() {
    string g = cfg["guardar"];
    if (pendiente == null || g == "manual") { reloj.Stop(); return; }
    if (g == "ya") { reloj.Stop(); reloj.Interval = 400; reloj.Start(); }
    else if (!reloj.Enabled) { reloj.Interval = int.Parse(g) * 60000; reloj.Start(); }
  }
  public bool SaveNow() { reloj.Stop(); return Escribir(); }
  internal bool Escribir() {
    if (pendiente == null) { Estado(); return true; }
    if (bloqueado) return false;
    try {
      Directory.CreateDirectory(dir);
      CopiaAutomatica();
      EscribirArchivo(datos, pendiente, previo);
      enDisco = pendiente; pendiente = null; error = ""; ultimo = DateTime.Now;
    } catch (Exception e) {
      error = e.Message;
      if (!Manual) { reloj.Stop(); reloj.Interval = 15000; reloj.Start(); }
    }
    Estado(); return error == "";
  }
  /* escribe aparte y cambia de golpe: un corte de luz no deja el archivo a medias */
  static void EscribirArchivo(string f, string t, string anterior) {
    string tmp = f + ".tmp";
    using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) {
      var b = U8.GetBytes(t); s.Write(b, 0, b.Length); s.Flush(true);
    }
    if (File.Exists(f)) File.Replace(tmp, f, anterior, true); else File.Move(tmp, f);
  }
  static string Sello() { return DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture); }
  void CopiaAutomatica() {
    if (cfg["copias"] == "no" || !File.Exists(datos)) return;
    if (cfg["copias"] == "sesion" ? copiaSesion : Hay(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "_*_todo_auto*.json")) return;
    Directory.CreateDirectory(dirCopias);
    File.Copy(datos, Libre("todo", "auto")); copiaSesion = true;
    Podar("todo", int.Parse(cfg["conservar"]));
  }
  bool Hay(string p) { return Directory.Exists(dirCopias) && Directory.GetFiles(dirCopias, p).Length > 0; }
  string Libre(string modo, string motivo) {
    string b = Path.Combine(dirCopias, Sello() + "_" + modo + "_" + motivo), f = b + ".json";
    for (int i = 2; File.Exists(f); i++) f = b + "-" + i + ".json";
    return f;
  }
  static bool EsCopia(string n, string modo) {
    DateTime d; var p = Path.GetFileNameWithoutExtension(n).Split('_');
    return p.Length == 4 && DateTime.TryParseExact(p[0] + "_" + p[1], "yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && (modo == null || p[2] == modo);
  }
  void Podar(string modo, int n) {
    foreach (var f in Directory.GetFiles(dirCopias, "*.json").Where(f => EsCopia(f, modo)).OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).Skip(n))
      try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
  }
  public bool Copy(string modo, string motivo, string json) {
    if (modo != "pve" && modo != "pvp" && modo != "todo" || !motivo.All(c => c >= 'a' && c <= 'z')) return false;
    try { Directory.CreateDirectory(dirCopias); EscribirArchivo(Libre(modo, motivo), json, null); Podar(modo, modo == "todo" ? Math.Max(30, int.Parse(cfg["conservar"])) : 20); return true; }
    catch (Exception e) { error = e.Message; Estado(); return false; }
  }
  internal bool CopiarPendiente() { return pendiente == null || Copy("todo", "singuardar", pendiente); }
  public string Copies() {
    if (!Directory.Exists(dirCopias)) return "";
    return string.Join("|", Directory.GetFiles(dirCopias, "*.json").Where(f => EsCopia(f, null)).Select(f => Path.GetFileName(f)).OrderByDescending(f => f, StringComparer.Ordinal));
  }
  public string ReadCopy(string n) {
    try { return n == Path.GetFileName(n) && EsCopia(n, null) ? File.ReadAllText(Path.Combine(dirCopias, n), U8) : ""; } catch (Exception) { return ""; }
  }
  public string Folder() { return dir; }
  public bool OpenFolder() {
    try { Directory.CreateDirectory(dir); Process.Start("explorer.exe", "\"" + dir + "\""); return true; } catch (Exception) { return false; }
  }
  public string GetConfig(string k) { return validos.ContainsKey(k) ? cfg[k] : ""; }
  public bool SetConfig(string k, string v) {
    if (!validos.ContainsKey(k) || !validos[k].Contains(v)) return false;
    cfg[k] = v; bool ok = GuardarCfg();
    if (k == "guardar") { reloj.Stop(); Programar(); Estado(); }
    return ok;
  }
  internal void Ventana(string v) { if (cfg["ventana"] != v) { cfg["ventana"] = v; GuardarCfg(); } }
  bool GuardarCfg() {
    try { Directory.CreateDirectory(dir); EscribirArchivo(ini, string.Join("\r\n", cfg.Select(x => x.Key + "=" + x.Value)), null); return true; }
    catch (Exception) { return false; }
  }
  public string State() {
    return "{\"p\":" + (pendiente != null ? "true" : "false") + ",\"t\":" + (ultimo == default(DateTime) ? "0" : ((long)(ultimo.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalMilliseconds).ToString(CultureInfo.InvariantCulture)) + ",\"e\":" + (error == "" ? "false" : "true") + "}";
  }
  void Estado() { Avisar(State()); }
}

/* ---------- ventana ---------- */
class Ventana : Form {
  const string Origen = "https://diario-tarkov.example/";
  readonly Almacen alm; readonly string cache;
  readonly WebView2 web = new WebView2();
  readonly Label pausa = new Label();
  readonly System.Windows.Forms.Timer mirar = new System.Windows.Forms.Timer { Interval = 2000 };
  Win.WinEvent hook; IntPtr hHook;
  bool dormida, cerrando, listo;

  public Ventana(string datos, string cache) {
    this.cache = cache; alm = new Almacen(datos);
    Text = "Diario de Tarkov"; BackColor = Color.FromArgb(14, 19, 20);
    AutoScaleMode = AutoScaleMode.Dpi; MinimumSize = new Size(420, 480);
    Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    Colocar();
    pausa.Dock = DockStyle.Fill; pausa.TextAlign = ContentAlignment.MiddleCenter; pausa.ForeColor = Color.FromArgb(150, 164, 168);
    pausa.Font = new Font("Segoe UI", 12); pausa.Text = "En pausa para no gastar recursos.\nHaz clic para volver."; pausa.Visible = false;
    pausa.Click += delegate { Despertar(); };
    web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor;
    Controls.Add(web); Controls.Add(pausa);
    mirar.Tick += delegate { mirar.Stop(); Revisar(); };
    Load += async delegate { await Iniciar(); };
  }
  void Colocar() {
    StartPosition = FormStartPosition.CenterScreen;
    var a = Screen.PrimaryScreen.WorkingArea; Size = new Size(Math.Min(1360, a.Width - 40), Math.Min(900, a.Height - 40));
    var p = alm.Cfg("ventana").Split(','); int x, y, w, h;
    if (p.Length == 5 && int.TryParse(p[0], out x) && int.TryParse(p[1], out y) && int.TryParse(p[2], out w) && int.TryParse(p[3], out h)) {
      var r = new Rectangle(x, y, w, h);
      if (w >= 420 && h >= 480 && Screen.AllScreens.Any(s => { var i = Rectangle.Intersect(s.WorkingArea, r); return i.Width > 200 && i.Height > 150; })) { StartPosition = FormStartPosition.Manual; Bounds = r; }
      if (p[4] == "1") WindowState = FormWindowState.Maximized;
    }
  }
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int v = 1; Win.DwmSetWindowAttribute(Handle, 20, ref v, 4); }

  async Task Iniciar() {
    try {
      /* pintado por software: no quita grafica al juego. Sin servicios de fondo de Edge */
      var op = new CoreWebView2EnvironmentOptions("--disable-gpu --disable-background-networking --disable-component-update --disable-sync --disable-extensions --renderer-process-limit=1 --js-flags=--optimize-for-size");
      var env = await CoreWebView2Environment.CreateAsync(null, cache, op);
      await web.EnsureCoreWebView2Async(env);
    } catch (WebView2RuntimeNotFoundException) {
      MessageBox.Show("Falta WebView2, el componente de Microsoft que muestra el diario. Instálalo desde https://developer.microsoft.com/microsoft-edge/webview2 y vuelve a abrir el programa.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
      cerrando = true; Close(); return;
    } catch (Exception ex) {
      MessageBox.Show("No se ha podido abrir el diario.\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
      cerrando = true; Close(); return;
    }
    var c = web.CoreWebView2; var s = c.Settings;
    s.AreDevToolsEnabled = false; s.IsStatusBarEnabled = false; s.IsGeneralAutofillEnabled = false; s.IsPasswordAutosaveEnabled = false;
    c.SetVirtualHostNameToFolderMapping("diario-tarkov.example", Path.Combine(Application.StartupPath, "web"), CoreWebView2HostResourceAccessKind.Allow);
    c.AddHostObjectToScript("host", alm);
    alm.Avisar = j => { if (listo && !dormida) try { c.PostWebMessageAsJson(j); } catch (Exception) { } };
    c.NavigationStarting += (o, e) => { if (!e.Uri.StartsWith(Origen, StringComparison.Ordinal)) { e.Cancel = true; Fuera(e.Uri); } };
    c.NewWindowRequested += (o, e) => { e.Handled = true; Fuera(e.Uri); };
    c.PermissionRequested += (o, e) => { e.State = CoreWebView2PermissionState.Deny; };
    c.NavigationCompleted += delegate { listo = true; };
    c.DocumentTitleChanged += delegate { if (c.DocumentTitle != "") Text = c.DocumentTitle; };
    c.ProcessFailed += (o, e) => BeginInvoke((Action)(() => {
      if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload();
      else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited && !cerrando) { if (!alm.Manual) alm.SaveNow(); else alm.CopiarPendiente(); cerrando = true; Application.Restart(); }
    }));
    c.Navigate(Origen + "index.html");
    hook = delegate { mirar.Stop(); mirar.Start(); };
    hHook = Win.SetWinEventHook(3, 3, IntPtr.Zero, hook, 0, 0, 0);
  }
  static void Fuera(string u) {
    Uri x; if (Uri.TryCreate(u, UriKind.Absolute, out x) && (x.Scheme == "https" || x.Scheme == "http")) try { Process.Start(x.AbsoluteUri); } catch (Exception) { }
  }

  /* ---------- segundo plano: sin sondeos, solo al cambiar la ventana activa ---------- */
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    if (web.CoreWebView2 == null) return;
    if (WindowState == FormWindowState.Minimized) Dormir(); else if (dormida) Despertar();
  }
  protected override void OnActivated(EventArgs e) { base.OnActivated(e); mirar.Stop(); if (WindowState != FormWindowState.Minimized) Despertar(); }
  void Revisar() {
    if (web.CoreWebView2 == null || cerrando || WindowState == FormWindowState.Minimized) return;
    IntPtr f = Win.GetForegroundWindow();
    if (f == Handle || f == IntPtr.Zero || ActiveForm != null) return;
    if (Tapada(f)) { Traza("tapada"); Dormir(); return; }
    if (dormida) Despertar();
    if (alm.Cfg("fondo") == "si") Memoria(CoreWebView2MemoryUsageTargetLevel.Low);
  }
  bool Tapada(IntPtr f) {
    var n = new StringBuilder(64); Win.GetClassName(f, n, 64); string k = n.ToString();
    if (k == "Progman" || k == "WorkerW" || k == "Shell_TrayWnd" || k == "XamlExplorerHostIslandWindow" || k == "MultitaskingViewFrame" || k == "ForegroundStaging") return false;
    if ((Win.GetWindowLong(f, -20) & 0x20) != 0) return false; /* capas que dejan pasar el raton */
    Win.RECT a, b;
    if (Win.DwmGetWindowAttribute(f, 9, out a, 16) != 0 || Win.DwmGetWindowAttribute(Handle, 9, out b, 16) != 0) return false;
    return a.L <= b.L && a.T <= b.T && a.R >= b.R && a.B >= b.B;
  }
  void Memoria(CoreWebView2MemoryUsageTargetLevel n) { try { if (web.CoreWebView2.MemoryUsageTargetLevel != n) web.CoreWebView2.MemoryUsageTargetLevel = n; } catch (Exception) { } }
  async void Dormir() {
    if (dormida || cerrando || !listo || alm.Cfg("fondo") != "si") return;
    dormida = true;
    await Vaciar();
    if (!alm.Manual) alm.SaveNow();
    if (!dormida || cerrando) return;
    pausa.Visible = true; web.Visible = false;
    Memoria(CoreWebView2MemoryUsageTargetLevel.Low);
    bool ok = false;
    try { ok = await web.CoreWebView2.TrySuspendAsync(); } catch (Exception) { }
    if (!dormida) { try { web.CoreWebView2.Resume(); } catch (Exception) { } return; }
    GC.Collect(); Soltar(Process.GetCurrentProcess().Id);
    try { foreach (var i in web.CoreWebView2.Environment.GetProcessInfos()) Soltar(i.ProcessId); } catch (Exception) { }
    Traza("dormida " + ok);
  }
  /* devuelve la RAM fisica a Windows; al volver se recupera sola */
  static void Soltar(int id) { try { using (var p = Process.GetProcessById(id)) Win.EmptyWorkingSet(p.Handle); } catch (Exception) { } }
  static void Traza(string s) { var f = Environment.GetEnvironmentVariable("DIARIO_TRAZA"); if (!string.IsNullOrEmpty(f)) try { File.AppendAllText(f, DateTime.Now.ToString("HH:mm:ss.f ") + s + "\r\n"); } catch (Exception) { } }
  void Despertar() {
    if (web.CoreWebView2 == null) return;
    bool d = dormida; dormida = false;
    if (d) { Traza("despierta"); web.Visible = true; pausa.Visible = false; try { web.CoreWebView2.Resume(); } catch (Exception) { } alm.Avisar(alm.State()); }
    Memoria(CoreWebView2MemoryUsageTargetLevel.Normal);
  }
  /* recoge la nota que se este escribiendo */
  async Task Vaciar() { try { await Task.WhenAny(web.CoreWebView2.ExecuteScriptAsync("nFlush()"), Task.Delay(1500)); } catch (Exception) { } }

  protected override void OnFormClosing(FormClosingEventArgs e) {
    base.OnFormClosing(e);
    if (!cerrando && web.CoreWebView2 != null) {
      if (e.CloseReason == CloseReason.WindowsShutDown) { if (alm.Manual) alm.CopiarPendiente(); else alm.SaveNow(); }
      else { e.Cancel = true; Terminar(); return; }
    }
    if (hHook != IntPtr.Zero) { Win.UnhookWinEvent(hHook); hHook = IntPtr.Zero; }
    var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
    alm.Ventana(string.Join(",", new[] { r.X, r.Y, r.Width, r.Height, WindowState == FormWindowState.Maximized ? 1 : 0 }));
  }
  async void Terminar() {
    cerrando = true;
    if (!dormida && listo) await Vaciar();
    if (alm.Pendiente) {
      if (alm.Manual) {
        var r = MessageBox.Show(this, "Tienes cambios sin guardar. ¿Quieres guardarlos antes de salir?", "Diario de Tarkov", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) { cerrando = false; return; }
        if (r == DialogResult.No) { Close(); return; }
      }
      if (!alm.SaveNow() && MessageBox.Show(this, "No se han podido guardar los últimos cambios.\n\n" + alm.Error + "\n\n¿Salir de todas formas y perderlos?", "Diario de Tarkov", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { cerrando = false; return; }
    }
    Close();
  }
  protected override void WndProc(ref Message m) {
    if (m.Msg == Programa.MsgMostrar && Programa.MsgMostrar != 0) { if (WindowState == FormWindowState.Minimized) WindowState = alm.Cfg("ventana").EndsWith(",1") ? FormWindowState.Maximized : FormWindowState.Normal; Activate(); Win.SetForegroundWindow(Handle); }
    else if (m.Msg == Programa.MsgCerrar && Programa.MsgCerrar != 0) BeginInvoke((Action)Close);
    base.WndProc(ref m);
  }
}
