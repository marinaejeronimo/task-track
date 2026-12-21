using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TaskTrack.Api.Common.Enums;

/// <summary>Reads an enum from the query string or route as a single name.</summary>
internal sealed class EnumNameModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var values = bindingContext.ValueProvider.GetValue(bindingContext.ModelName).Values;

        // A repeated parameter is joined with commas, so it matches no name and is rejected too.
        var text = values.ToString();
        if (string.IsNullOrWhiteSpace(text))
        {
            return Task.CompletedTask;
        }

        var metadata = bindingContext.ModelMetadata;
        if (EnumNames.Find(metadata.UnderlyingOrModelType, text) is { } value)
        {
            bindingContext.Result = ModelBindingResult.Success(value);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName,
                metadata.ModelBindingMessageProvider.AttemptedValueIsInvalidAccessor(
                    text, metadata.GetDisplayName()));
        }

        return Task.CompletedTask;
    }
}
