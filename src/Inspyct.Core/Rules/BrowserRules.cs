namespace Inspyct.Core.Rules;

/// <summary>¿El navegador está limpio?</summary>
public static class BrowserRules
{
    public static IEnumerable<Finding> Extensions(BrowserData data)
    {
        foreach (var name in data.Unreadable)
            yield return Make.One($"browser.unreadable.{name}", Area.Browser, Status.Unknown, "browser.unreadable", name);
        if (data.Browsers.Count == 0)
        {
            yield return Make.Good("browser", Area.Browser, "browser.none");
            yield break;
        }

        foreach (var browser in data.Browsers)
        {
            var active = data.Extensions.Where(e => e.Browser == browser && e.Enabled).DistinctBy(e => e.Id).ToList();
            var outside = active.Where(e => e.Origin != ExtensionOrigin.Store).ToList();
            foreach (var extension in outside)
                yield return Make.One($"browser.extension.{browser}.{extension.Id}", Area.Browser, Status.Fix,
                    extension.Origin == ExtensionOrigin.Forced ? "browser.extension.forced" : "browser.extension.outside", extension.Name, browser) with
                {
                    Details = [$"{extension.Id}  {extension.Origin}  {extension.Profile}"],
                    Fingerprint = $"{extension.Id}|{extension.Origin}",
                    Open = OpenTarget.BrowserExtensions,
                    OpenArgument = browser,
                    Steps = [new("step.extension.recognize"), new("step.extension.remove")],
                };

            var readers = active.Except(outside).Where(e => e.ReadsEverySite).OrderBy(e => e.Name).ToList();
            if (readers.Count > 0)
                yield return Make.One($"browser.readers.{browser}", Area.Browser, Status.Look, "browser.readers", readers.Count, browser,
                    string.Join(", ", readers.Select(e => e.Name).Take(4))) with
                {
                    Details = [.. readers.Select(e => $"{e.Name}  {e.Id}")],
                    Fingerprint = Make.Join(readers.Select(e => e.Id)),
                    Open = OpenTarget.BrowserExtensions,
                    OpenArgument = browser,
                    Steps = [new("step.extension.unused")],
                };

            if (outside.Count == 0 && readers.Count == 0)
                yield return Make.Good($"browser.extensions.{browser}", Area.Browser, "browser.extensions.good", active.Count, browser);
        }
    }

    public static IEnumerable<Finding> Notifications(BrowserData data)
    {
        foreach (var browser in data.Browsers)
        {
            var sites = data.Permissions.Where(p => p.Browser == browser && p.Kind == SitePermissionKind.Notifications)
                .Select(p => p.Site).Distinct().Order().ToList();
            yield return sites.Count == 0
                ? Make.Good($"browser.notifications.{browser}", Area.Browser, "browser.notifications.none", browser)
                : Make.One($"browser.notifications.{browser}", Area.Browser, Status.Look, "browser.notifications.some",
                    sites.Count, browser, string.Join(", ", sites.Take(3))) with
                {
                    Details = sites,
                    Fingerprint = Make.Join(sites),
                    Open = OpenTarget.BrowserNotifications,
                    OpenArgument = browser,
                    Steps = [new("step.notifications.review")],
                };
        }
    }

    public static IEnumerable<Finding> Policies(BrowserData data)
    {
        foreach (var group in data.Policies.GroupBy(p => p.Browser))
        {
            var forces = group.Any(p => p.ForcesExtension);
            yield return Make.One($"browser.policies.{group.Key}", Area.Browser, forces ? Status.Fix : Status.Look,
                forces ? "browser.policies.force" : "browser.policies.some", group.Key, group.Count()) with
            {
                Details = [.. group.Select(p => $"{p.Name} = {p.Value}")],
                Fingerprint = Make.Join(group.Select(p => $"{p.Name}={p.Value}")),
                Steps = [new("step.policies.work"), new("step.expert")],
            };
        }
        if (data.Browsers.Count > 0 && data.Policies.Count == 0)
            yield return Make.Good("browser.policies", Area.Browser, "browser.policies.none");
    }
}
