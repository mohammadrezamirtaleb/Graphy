using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;

namespace Pf.Data;

/// <summary>
/// High-performance memory-mapped columnar storage for massive datasets.
/// Pages are faulted in on-demand by the OS, enabling sub-second opens of gigabyte-scale files.
/// </summary>
public sealed class MemoryMappedColumn<T> : ColumnBase, IDisposable where T : unmanaged
{
    private readonly FileStream _fileStream;
    private readonly MemoryMappedFile _mmf;
    private readonly MemoryMappedViewAccessor _accessor;
    private readonly unsafe byte* _pointer;
    private readonly int _rowCount;
    private bool _disposed;

    public override ColumnDataType DataType => typeof(T) switch
    {
        _ when typeof(T) == typeof(double) => ColumnDataType.Numeric,
        _ when typeof(T) == typeof(long) => ColumnDataType.Integer,
        _ when typeof(T) == typeof(bool) => ColumnDataType.Boolean,
        _ => ColumnDataType.Numeric
    };

    public override int RowCount => _rowCount;

    public unsafe MemoryMappedColumn(string name, string filePath, int rowCount) : base(name)
    {
        ArgumentNullException.ThrowIfNull(filePath);

        _rowCount = rowCount;

        long byteLength = (long)rowCount * sizeof(T);
        _fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            _mmf = MemoryMappedFile.CreateFromFile(_fileStream, null, byteLength, MemoryMappedFileAccess.Read, HandleInheritability.None, false);
            _accessor = _mmf.CreateViewAccessor(0, byteLength, MemoryMappedFileAccess.Read);

            byte* ptr = null;
            _accessor.SafeMemoryMappedViewHandle.AcquirePointer(ref ptr);
            _pointer = ptr;
        }
        catch
        {
            _fileStream.Dispose();
            throw;
        }
    }

    public unsafe T this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if ((uint)index >= (uint)_rowCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            return *(T*)(_pointer + (long)index * sizeof(T));
        }
    }

    public unsafe ReadOnlySpan<T> AsReadOnlySpan()
    {
        return new ReadOnlySpan<T>(_pointer, _rowCount);
    }

    public override string GetFormattedValue(int row)
    {
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{this[row]}");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _accessor.SafeMemoryMappedViewHandle.ReleasePointer();
            _accessor.Dispose();
            _mmf.Dispose();
            _fileStream.Dispose();
            _disposed = true;
        }
    }
}
