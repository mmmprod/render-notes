using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Annoter.Essais;

/// Ce que fait une personne devant le PC : lancer l'app, cliquer, appuyer sur une touche. Et ce que Windows dit d'un programme.
static unsafe partial class Machine
{
    public static bool Agrandir(int l, int h)
    {
        var m = new DevMode { dmSize = (ushort)sizeof(DevMode), dmFields = 0x180000, dmPelsWidth = (uint)l, dmPelsHeight = (uint)h };
        return ChangeDisplaySettingsW(&m, 0) == 0;
    }

    /// Lance l'app comme le menu Démarrer, et rend ce qu'il a fallu faire.
    public static string Lancer(string famille)
    {
        int code = ((IApplicationActivationManager)new ApplicationActivationManager()).ActivateApplication(famille + "!App", "", 2, out _);
        if (code == 0) return "lancée par Windows";
        Process.Start("explorer.exe", "shell:AppsFolder\\" + famille + "!App"); // Windows peut refuser à un programme administrateur
        return "lancée par l'explorateur, le lancement direct a rendu 0x" + code.ToString("X8");
    }

    /// Les programmes de l'écran web de l'app, reconnus au dossier qu'ils utilisent.
    public static List<int> EcranWeb(string famille)
    {
        using var q = new System.Management.ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='msedgewebview2.exe'");
        return [.. q.Get().Cast<System.Management.ManagementBaseObject>().Where(o => (o["CommandLine"] as string ?? "").Contains(famille, StringComparison.OrdinalIgnoreCase)).Select(o => Convert.ToInt32(o["ProcessId"]))];
    }

    public static nint Fenetre(string titre) => FindWindowW("ApplicationFrameWindow", titre);
    public static void PleinEcran(nint f) { ShowWindow(f, 3); SetForegroundWindow(f); }
    public static nint DevantNous() => GetForegroundWindow();
    public static void Garer() => SetCursorPos(1, 540);
    public static void Reduire(nint f) => ShowWindow(f, 6);
    public static void Rouvrir(nint f) { ShowWindow(f, 9); SetForegroundWindow(f); }
    public static bool Reduite(nint f) => IsIconic(f);
    public static void Fermer(nint f) => PostMessageW(f, 0x10, 0, 0);

    /// La mémoire que ces programmes tiennent pour eux seuls, en Mo : la colonne « Mémoire » du Gestionnaire des tâches.
    public static double Memoire(IEnumerable<int> pids) => Memoires(pids).Values.Sum();

    public static Dictionary<int, double> Memoires(IEnumerable<int> pids)
    {
        using var q = new System.Management.ManagementObjectSearcher("SELECT IDProcess, WorkingSetPrivate FROM Win32_PerfRawData_PerfProc_Process");
        var l = pids.ToHashSet();
        return q.Get().Cast<System.Management.ManagementBaseObject>().Where(o => l.Contains(Convert.ToInt32(o["IDProcess"]))).ToDictionary(o => Convert.ToInt32(o["IDProcess"]), o => Convert.ToDouble(o["WorkingSetPrivate"]) / 1048576);
    }

    /// Le rôle de chaque programme de l'écran web : page, image, réseau...
    public static string Role(int pid)
    {
        using var q = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid);
        var c = q.Get().Cast<System.Management.ManagementBaseObject>().Select(o => o["CommandLine"] as string ?? "").FirstOrDefault() ?? "";
        var t = System.Text.RegularExpressions.Regex.Match(c, @"--type=([\w-]+)").Groups[1].Value;
        return !c.Contains("msedgewebview2") ? "app" : t == "" ? "chef" : t + System.Text.RegularExpressions.Regex.Match(c, @"--utility-sub-type=[\w.]*?(\w+)(?=\s|$)").Groups[1].Value;
    }

    /// Réduit toutes les fenêtres, pour que rien ne cache l'app sur les captures.
    public static void ReduireTout() => ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!).MinimizeAll();

    public static void Cliquer(int x, int y, bool droit = false)
    {
        SetCursorPos(x - 3, y); Thread.Sleep(40); SetCursorPos(x, y); Thread.Sleep(80);
        mouse_event(droit ? 8u : 2u, 0, 0, 0, 0); Thread.Sleep(50); mouse_event(droit ? 16u : 4u, 0, 0, 0, 0);
    }

    /// Prend à la souris ce qui est au premier point et le lâche au second, sans hâte, comme une main.
    public static void Glisser(int x1, int y1, int x2, int y2, Action? enChemin = null)
    {
        SetCursorPos(x1, y1); Thread.Sleep(200);
        mouse_event(2, 0, 0, 0, 0); Thread.Sleep(200);
        for (int i = 1; i <= 40; i++) { SetCursorPos(x1 + (x2 - x1) * i / 40, y1 + (y2 - y1) * i / 40); mouse_event(1, i % 2 * 2 - 1, 0, 0, 0); Thread.Sleep(25); }
        for (int i = 0; i < 6; i++) { SetCursorPos(x2 + i % 2, y2); mouse_event(1, i % 2 * 2 - 1, 0, 0, 0); Thread.Sleep(100); }
        enChemin?.Invoke();
        mouse_event(4, 0, 0, 0, 0); Thread.Sleep(300);
    }

    public static void FermerExplorateurs() { for (nint f, i = 0; i < 5 && (f = FindWindowW("CabinetWClass", null)) != 0; i++) { Fermer(f); Thread.Sleep(700); } }

    public static bool ExplorateurOuvert() => FindWindowW("CabinetWClass", null) != 0;

    /// La vraie touche flèche du clavier, enfoncée puis relâchée.
    public static void Fleche(bool droite)
    {
        var (touche, place) = droite ? ((byte)0x27, (byte)0x4D) : ((byte)0x25, (byte)0x4B);
        keybd_event(touche, place, 1, 0); Thread.Sleep(40); keybd_event(touche, place, 3, 0);
    }

    /// Dit si Windows tient ce programme dans une enceinte, et avec quelles permissions.
    public static (bool enfermee, string permissions) Enceinte(int pid)
    {
        var p = OpenProcess(0x1000, false, pid);
        if (p == 0) return (false, "programme illisible, code " + Marshal.GetLastPInvokeError());
        try
        {
            if (!OpenProcessToken(p, 8, out var t)) return (false, "droits illisibles, code " + Marshal.GetLastPInvokeError());
            try
            {
                int v = 0, n;
                if (!GetTokenInformation(t, 29, &v, 4, &n)) return (false, "enceinte illisible, code " + Marshal.GetLastPInvokeError());
                GetTokenInformation(t, 30, null, 0, &n);
                var b = new byte[Math.Max(n, 8)];
                var l = new List<string>();
                fixed (byte* q = b)
                {
                    if (!GetTokenInformation(t, 30, q, n, &n)) return (false, "permissions illisibles, code " + Marshal.GetLastPInvokeError());
                    for (int i = 0; i < *(int*)q; i++)
                    {
                        nint sid = *(nint*)(q + 8 + 16 * i);
                        if (ConvertSidToStringSidW(sid, out var s)) { l.Add(Nom(Marshal.PtrToStringUni(s)!)); LocalFree(s); }
                    }
                }
                return (v != 0, l.Count == 0 ? "aucune" : string.Join(", ", l));
            }
            finally { CloseHandle(t); }
        }
        finally { CloseHandle(p); }
    }

    /// Le niveau de droits d'un programme : 4096 pour une app enfermée, 8192 pour un programme ordinaire, 12288 pour un administrateur.
    public static string Niveau(int pid)
    {
        nint p = OpenProcess(0x1000, false, pid), t = 0;
        try
        {
            var b = stackalloc byte[100];
            int n;
            return p != 0 && OpenProcessToken(p, 8, out t) && GetTokenInformation(t, 25, b, 100, &n) && ConvertSidToStringSidW(*(nint*)b, out var s) ? Marshal.PtrToStringUni(s)!.Split('-')[^1] : "code " + Marshal.GetLastPInvokeError();
        }
        finally { if (t != 0) CloseHandle(t); if (p != 0) CloseHandle(p); }
    }

    /// Lance un programme avec les droits ordinaires d'une personne : les épreuves, elles, tournent en administrateur.
    public static int LancerOrdinaire(string commande)
    {
        void Ou(bool b, string quoi) { if (!b) throw new Exception(quoi + ", code " + Marshal.GetLastPInvokeError()); }
        Ou(OpenProcessToken(GetCurrentProcess(), 0xF01FF, out var moi), "droits illisibles");
        Ou(DuplicateTokenEx(moi, 0xF01FF, 0, 2, 1, out var t), "droits non copiés");
        Ou(ConvertStringSidToSidW("S-1-16-8192", out var sid), "niveau inconnu");
        var niveau = stackalloc nint[2];
        (niveau[0], niveau[1]) = (sid, 0x20);
        Ou(SetTokenInformation(t, 25, niveau, 16 + 12), "niveau non baissé");
        var debut = stackalloc byte[104];
        new Span<byte>(debut, 104).Clear();
        *(int*)debut = 104;
        var infos = stackalloc nint[3];
        fixed (char* c = commande + "\0") Ou(CreateProcessAsUserW(t, null, c, 0, 0, false, 0, 0, null, debut, infos), "programme non lancé");
        return ((int*)infos)[4];
    }

    static string Nom(string sid) => sid switch
    {
        "S-1-15-3-1" => "Internet", "S-1-15-3-2" => "Internet, serveur", "S-1-15-3-3" => "réseau privé",
        "S-1-15-3-4" => "Images", "S-1-15-3-5" => "Vidéos", "S-1-15-3-6" => "Musique", "S-1-15-3-7" => "Documents", _ => sid
    };

    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationActivationManager
    {
        [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string app, [MarshalAs(UnmanagedType.LPWStr)] string arguments, int options, out uint pid);
    }

    [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
    class ApplicationActivationManager;

    [StructLayout(LayoutKind.Explicit, Size = 220)]
    struct DevMode
    {
        [FieldOffset(68)] public ushort dmSize;
        [FieldOffset(72)] public uint dmFields;
        [FieldOffset(172)] public uint dmPelsWidth;
        [FieldOffset(176)] public uint dmPelsHeight;
    }

    [DllImport("user32.dll")] static extern int ChangeDisplaySettingsW(DevMode* m, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string classe, string? titre);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint f);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint f, int n);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(nint f);
    [DllImport("user32.dll")] static extern bool PostMessageW(nint f, uint m, nint a, nint b);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, int d, nint e);
    [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, nint e);
    [DllImport("kernel32.dll", SetLastError = true)] static extern nint OpenProcess(uint a, bool h, int pid);
    [DllImport("kernel32.dll")] static extern nint GetCurrentProcess();
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool DuplicateTokenEx(nint t, uint a, nint s, int emprunt, int sorte, out nint n);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetTokenInformation(nint t, int c, void* b, int n);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool ConvertStringSidToSidW(string s, out nint sid);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessAsUserW(nint t, string? programme, char* commande, nint a, nint b, bool h, uint o, nint e, string? dossier, void* debut, void* infos);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll")] static extern nint LocalFree(nint h);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(nint p, uint a, out nint t);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(nint t, int c, void* b, int n, int* r);
    [DllImport("advapi32.dll")] static extern bool ConvertSidToStringSidW(nint sid, out nint s);
}
