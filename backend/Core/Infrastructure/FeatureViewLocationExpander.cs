using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Razor;

namespace Wavelengths.Core.Infrastructure;

// Teaches Razor to find views inside feature folders, so a feature keeps its
// controller and views together under Features/<Feature>/.
//
// Resolution order (first match wins):
//   /Features/<Feature>/Views/<Action>.cshtml   (feature from controller namespace)
//   /Features/<Controller>/Views/<Action>.cshtml (fallback: feature == controller name)
//   /Views/Shared/<Action>.cshtml                (shared layout, partials, error)
public class FeatureViewLocationExpander : IViewLocationExpander
{
    public void PopulateValues(ViewLocationExpanderContext context)
    {
        // Captured into the view-location cache key so lookups stay correct per feature.
        context.Values["feature"] =
            GetFeatureName(context.ActionContext.ActionDescriptor as ControllerActionDescriptor);
    }

    public IEnumerable<string> ExpandViewLocations(
        ViewLocationExpanderContext context, IEnumerable<string> viewLocations)
    {
        var feature = context.Values.TryGetValue("feature", out var value) ? value : null;

        var featureLocations = new[]
        {
            $"/Features/{feature}/Views/{{0}}.cshtml",
            "/Features/{1}/Views/{0}.cshtml",
            "/Views/Shared/{0}.cshtml",
        };

        return featureLocations.Concat(viewLocations);
    }

    // Pulls the feature name out of a controller namespace like
    // "Wavelengths.Features.Forums" -> "Forums". Falls back to the controller
    // name when the namespace isn't under .Features.
    private static string GetFeatureName(ControllerActionDescriptor? descriptor)
    {
        if (descriptor is null)
        {
            return string.Empty;
        }

        var ns = descriptor.ControllerTypeInfo.Namespace ?? string.Empty;
        const string marker = ".Features.";
        var index = ns.IndexOf(marker, StringComparison.Ordinal);

        if (index < 0)
        {
            return descriptor.ControllerName;
        }

        return ns[(index + marker.Length)..].Split('.')[0];
    }
}
