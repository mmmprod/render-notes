using System.Diagnostics;
using System.Text;
using System.Windows.Automation;

namespace Annoter.Essais;

/// Les fenêtres de Windows « choisir un dossier » et « choisir un fichier », manœuvrées comme le ferait une personne.
static class Selecteur
{
    public static void Choisir(string chemin, Action regarder, bool fichier = false)
    {
        AutomationElement? champ = null, bouton = null;
        try
        {
            Appli.Attendre(() =>
            {
                foreach (var f in Fenetres())
                {
                    champ = f.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.AutomationIdProperty, fichier ? "1148" : "1152"), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit)));
                    bouton = f.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.AutomationIdProperty, "1"),
                        new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.SplitButton))));
                    if (champ != null && bouton != null) return true;
                }
                return false;
            }, 30, "la fenêtre de choix de Windows n'est pas apparue");
        }
        catch (TimeoutException) { Console.WriteLine(Inventaire()); throw; }
        Thread.Sleep(700);
        ((ValuePattern)champ!.GetCurrentPattern(ValuePattern.Pattern)).SetValue(chemin);
        Thread.Sleep(500);
        regarder();
        ((InvokePattern)bouton!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    static IEnumerable<AutomationElement> Fenetres()
    {
        foreach (AutomationElement f in AutomationElement.RootElement.FindAll(TreeScope.Children, Condition.TrueCondition)) yield return f;
    }

    /// Ce qui est à l'écran, quand la fenêtre attendue n'y est pas.
    public static string Inventaire()
    {
        var s = new StringBuilder("Fenêtres à l'écran :\n");
        void Dire(AutomationElement e, int n)
        {
            try
            {
                var c = e.Current;
                string p; try { p = Process.GetProcessById(c.ProcessId).ProcessName; } catch { p = "?"; }
                s.Append(' ', n * 2).AppendLine($"{c.ControlType.ProgrammaticName} « {c.Name} » id={c.AutomationId} classe={c.ClassName} {p}");
                if (n < 4) foreach (AutomationElement x in e.FindAll(TreeScope.Children, Condition.TrueCondition)) Dire(x, n + 1);
            }
            catch (ElementNotAvailableException) { }
        }
        foreach (var f in Fenetres()) Dire(f, 0);
        return s.ToString();
    }
}
