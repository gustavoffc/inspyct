namespace Inspyct.Core.Rules;

/// <summary>¿Me ven o me escuchan?</summary>
public static class PrivacyRules
{
    public static IEnumerable<Finding> Uses(DeviceKind device, IReadOnlyList<DeviceUse> all)
    {
        var name = device.ToString().ToLowerInvariant();
        var uses = all.Where(u => u.Device == device).OrderByDescending(u => u.Start).ToList();
        var open = device switch
        {
            DeviceKind.Camera => OpenTarget.CameraPrivacy,
            DeviceKind.Microphone => OpenTarget.MicrophonePrivacy,
            _ => OpenTarget.LocationPrivacy,
        };

        foreach (var use in uses.Where(u => u.InUse))
            yield return Make.One($"privacy.{name}.now.{use.App}", Area.Privacy, Status.Look, $"privacy.{name}.now", use.App, use.Start) with
            {
                Details = Make.Lines(use.Program?.Path, Signer(use)),
                Fingerprint = use.Program?.Path ?? use.App,
                Open = open,
                Steps = [new("step.privacy.close"), new("step.privacy.block")],
            };

        var doubtful = uses.Where(u => !u.InUse && u.Program is { } p
            && (p.Signature.IsDoubtful || (p.Signature.State == SignatureState.Missing && RiskyPlaces.Contains(p.Path)))).ToList();
        if (doubtful.Count > 0)
            yield return Make.One($"privacy.{name}.doubtful", Area.Privacy, Status.Look, $"privacy.{name}.doubtful",
                doubtful.Count, string.Join(", ", doubtful.Select(u => u.App).Distinct().Take(4))) with
            {
                Details = [.. doubtful.Select(Line)],
                Fingerprint = Make.Join(doubtful.Select(u => u.Program!.Path + u.Program.Stamp)),
                Open = open,
                Steps = [new("step.privacy.recognize"), new("step.privacy.block")],
            };

        if (uses.Count == 0)
            yield return Make.Good($"privacy.{name}", Area.Privacy, $"privacy.{name}.never") with { Open = open };
        else if (uses.Count > doubtful.Count + uses.Count(u => u.InUse))
        {
            var known = uses.Except(doubtful).Where(u => !u.InUse).ToList();
            yield return Make.Good($"privacy.{name}", Area.Privacy, $"privacy.{name}.known", known.Count, known[0].App, known[0].Start) with
            {
                Details = [.. known.Select(Line)],
                Open = open,
            };
        }
    }

    private static string Line(DeviceUse use) => $"{use.Start:yyyy-MM-dd HH:mm}  {use.App}  {use.Program?.Path}".TrimEnd();

    private static string? Signer(DeviceUse use) => use.Program?.Signature.Signer;

    public static IEnumerable<Finding> Sites(BrowserData data)
    {
        foreach (var kind in (SitePermissionKind[])[SitePermissionKind.Camera, SitePermissionKind.Microphone])
        {
            var name = kind.ToString().ToLowerInvariant();
            var groups = data.Permissions.Where(p => p.Kind == kind).GroupBy(p => p.Browser).ToList();
            foreach (var group in groups)
            {
                var sites = group.Select(p => p.Site).Distinct().Order().ToList();
                yield return Make.One($"privacy.sites.{name}.{group.Key}", Area.Privacy, Status.Look, $"privacy.sites.{name}",
                    sites.Count, group.Key, string.Join(", ", sites.Take(3))) with
                {
                    Details = sites,
                    Fingerprint = Make.Join(sites),
                    Open = OpenTarget.BrowserSitePermissions,
                    OpenArgument = $"{group.Key}|{name}",
                    Steps = [new("step.sites.review")],
                };
            }
            if (groups.Count == 0) yield return Make.Good($"privacy.sites.{name}", Area.Privacy, $"privacy.sites.{name}.none");
        }
    }
}
