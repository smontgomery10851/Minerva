namespace Minerva.App.Models;

public enum LoreType { Aegis, Arachne, Mens, Sulis, TheRecord, Quinquatria }

public record LoreEntry(string Name, string Myth, string Feature);

public static class LoreContent
{
    private static readonly Dictionary<LoreType, LoreEntry> _entries = new()
    {
        [LoreType.Sulis] = new("Sulis",
            "Sulis Minerva was worshipped at the sacred hot springs of Aquae Sulis in Roman Britain — modern-day Bath. She was a healer, a fuser of Roman and Celtic wisdom.",
            "In Minerva, Sulis watches your development environment and surfaces what is broken, unhealthy, or in need of care."),

        [LoreType.Mens] = new("Mens",
            "The name Minerva derives from the Latin 'mens' — mind, intellect, purpose. It is the quality that separates the craftsman from the laborer.",
            "Mens is the intelligence layer of Minerva: the part that reasons about your repositories and speaks clearly when something needs your attention."),

        [LoreType.Arachne] = new("Arachne",
            "Arachne was a mortal weaver who challenged Minerva to a contest. Minerva transformed her into a spider — condemned to weave forever.",
            "In Minerva, Arachne carries the threads of communication outward: webhooks, Slack alerts, notifications. She weaves still."),

        [LoreType.Aegis] = new("Aegis",
            "In Roman mythology, the Aegis was the divine shield of Minerva and Jupiter — a symbol of absolute protection and authority. Nothing passed through it without consent.",
            "In Minerva, the Aegis is the approval gate. No destructive operation executes without passing through it."),

        [LoreType.TheRecord] = new("The Record",
            "Each year, Romans drove a nail into the wall of Minerva's temple on the Aventine Hill — a permanent, dated mark and official record of time passed.",
            "In Minerva, The Record is your audit log. Every approved operation drives a nail."),

        [LoreType.Quinquatria] = new("Quinquatria",
            "Quinquatria was Minerva's five-day festival honoring craftsmen, artists, and teachers. The first day was peaceful — her birthday. The next four celebrated the craft.",
            "In Minerva, your Quinquatria is the daily digest: a craftsman's morning briefing on the work ahead and the work behind.")
    };

    public static LoreEntry Get(LoreType type) => _entries[type];
}
