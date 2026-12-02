using Media.Domain.Assets;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Media.Infrastructure.ValueConverters;

internal class MediaIdValueConverter : ValueConverter<MediaId, Guid>
{
    public MediaIdValueConverter()
        : base(id => id.Value, value => MediaId.From(value)) { }
}
