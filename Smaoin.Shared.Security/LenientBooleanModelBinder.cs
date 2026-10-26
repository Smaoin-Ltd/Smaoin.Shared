using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Smaoin.Shared.Security;

/// <summary>
/// A <see cref="bool"/> model binder that never throws on malformed input.
/// <para>
/// A checkbox posted with an unparseable value — e.g. a scanner posting a 44-digit number into a
/// "remember me" field — otherwise leaves that raw value as the ModelState <em>attempted value</em>.
/// The checkbox tag helper then converts it back to <see cref="bool"/> while RE-RENDERING the form
/// (<c>DefaultHtmlGenerator.GenerateCheckBox</c> → <c>BooleanConverter.ConvertFrom</c>) and throws an
/// uncaught <see cref="FormatException"/>, 500-ing the page. (ZAP mislabels this "Integer Overflow
/// Error" — there is no arithmetic; it is a checkbox that cannot draw itself.)
/// </para>
/// <para>
/// Coercing unparseable input to a clean <c>false</c>, and recording a clean attempted value, makes the
/// whole class of bug impossible for every checkbox on the site. Registered globally via
/// <c>AddSmaoinLenientBoolBinding()</c>. Non-nullable <see cref="bool"/> ONLY — <c>bool?</c> is left to
/// the default binder so a genuinely tri-state field can still be null.
/// </para>
/// </summary>
internal sealed class LenientBooleanModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);

        // Absent (an unchecked checkbox with no hidden companion field) → false, exactly as the
        // framework's own bool binder does.
        if (valueResult == ValueProviderResult.None)
        {
            bindingContext.Result = ModelBindingResult.Success(false);
            return Task.CompletedTask;
        }

        var raw = valueResult.FirstValue;

        // "true"/"false" (case-insensitive) parse normally; the HTML checkbox literal "on" is true;
        // ANYTHING else — including malformed junk — is false. bool.TryParse never throws.
        var value = bool.TryParse(raw, out var parsed)
            ? parsed
            : string.Equals(raw, "on", StringComparison.OrdinalIgnoreCase);

        // Record a CLEAN attempted value ("true"/"false") so the checkbox re-render converts a valid
        // bool string, never the original junk — this is what removes the render-time FormatException.
        var clean = value ? "true" : "false";
        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, clean, clean);

        bindingContext.Result = ModelBindingResult.Success(value);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Supplies <see cref="LenientBooleanModelBinder"/> for non-nullable <see cref="bool"/> targets.
/// Inserted at the FRONT of the provider list so it wins over the framework's default bool binder.
/// </summary>
internal sealed class LenientBooleanModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Metadata.ModelType == typeof(bool)
            ? new LenientBooleanModelBinder()
            : null;
    }
}
