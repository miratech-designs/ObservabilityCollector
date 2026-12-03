using System.Collections.Concurrent;

namespace ObservabilityCollector.Core.Storage;

/// <summary>
/// A lock-free ring buffer for fixed-size history.
/// Thread-safe for concurrent writes and reads.
/// </summary>
/// <typeparam name="T">The type of items stored in the buffer.</typeparam>
public sealed class RingBuffer<T>
{
    private readonly T?[] _buffer;
    private readonly int _capacity;
    private int _head;      // Next write position
    private int _count;     // Current item count (max = capacity)
    private long _sequence; // Monotonic sequence for ordering

    public RingBuffer(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive");

        _buffer = new T[capacity];
        _capacity = capacity;
        _head = 0;
        _count = 0;
        _sequence = 0;
    }

    /// <summary>
    /// Gets the current number of items in the buffer.
    /// </summary>
    public int Count => Volatile.Read(ref _count);

    /// <summary>
    /// Gets the maximum capacity of the buffer.
    /// </summary>
    public int Capacity => _capacity;

    /// <summary>
    /// Adds an item to the buffer. Oldest items are overwritten if full.
    /// </summary>
    /// <param name="item">The item to add.</param>
    public void Add(T item)
    {
        var currentHead = Volatile.Read(ref _head);
        var currentCount = Volatile.Read(ref _count);

        // Calculate write position
        var slot = Interlocked.Increment(ref _sequence) - 1;
        var index = (int)(slot % _capacity);

        // Write to buffer
        _buffer[index] = item;

        // Update head and count atomically
        if (currentCount < _capacity)
        {
            Interlocked.Increment(ref _count);
        }
        else
        {
            // Buffer is full, advance head to overwrite oldest
            int newHead = (index + 1) % _capacity;
            Interlocked.Exchange(ref _head, newHead);
        }
    }

    /// <summary>
    /// Gets all items in chronological order (oldest first).
    /// </summary>
    /// <returns>Array of items, oldest first.</returns>
    public T[] ToArray()
    {
        var count = Count;
        if (count == 0)
            return Array.Empty<T>();

        var result = new T[count];
        var head = Volatile.Read(ref _head);
        var actualCount = Math.Min(count, _capacity);

        for (var i = 0; i < actualCount; i++)
        {
            var index = (head + i) % _capacity;
            result[i] = _buffer[index]!;
        }

        return result;
    }

    /// <summary>
    /// Gets the most recent N items in chronological order (oldest first).
    /// </summary>
    /// <param name="count">Maximum number of items to return.</param>
    /// <returns>Array of items, oldest first.</returns>
    public T[] GetLatest(int count)
    {
        var currentCount = Count;
        if (currentCount == 0)
            return Array.Empty<T>();

        var actualCount = Math.Min(count, currentCount);
        var result = new T[actualCount];
        var head = Volatile.Read(ref _head);

        // Start from the oldest position among the latest items
        var startOffset = (currentCount - actualCount) % _capacity;
        var startIndex = (head + startOffset) % _capacity;

        for (var i = 0; i < actualCount; i++)
        {
            var index = (startIndex + i) % _capacity;
            result[i] = _buffer[index]!;
        }

        return result;
    }

    /// <summary>
    /// Clears all items from the buffer.
    /// </summary>
    public void Clear()
    {
        Interlocked.Exchange(ref _head, 0);
        Interlocked.Exchange(ref _count, 0);
        Interlocked.Exchange(ref _sequence, 0);

        for (var i = 0; i < _capacity; i++)
        {
            _buffer[i] = default!;
        }
    }

    /// <summary>
    /// Returns items in reverse chronological order (newest first).
    /// </summary>
    /// <param name="count">Maximum number of items to return.</param>
    /// <returns>Array of items, newest first.</returns>
    public T[] ToArrayNewestFirst(int count)
    {
        var currentCount = Count;
        if (currentCount == 0)
            return Array.Empty<T>();

        var actualCount = Math.Min(count, currentCount);
        var result = new T[actualCount];
        var head = Volatile.Read(ref _head);

        // Start from newest and go backwards
        for (var i = 0; i < actualCount; i++)
        {
            var index = (head + currentCount - 1 - i) % _capacity;
            result[i] = _buffer[index]!;
        }

        return result;
    }
}