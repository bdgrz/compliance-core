using System.Collections.Immutable;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;

namespace Badger.Execution;

static class PortiaPageExtensions
{
    public static Page<T> ToPortiaPage<T>(this KvDirectoryPage<T> page) =>
        new(page.Items.ToImmutableArray(), page.NextCursor);
}
