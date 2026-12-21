using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TaskTrack.Api.Common.Enums;

internal sealed class EnumNameModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.IsEnum ? new EnumNameModelBinder() : null;
}
