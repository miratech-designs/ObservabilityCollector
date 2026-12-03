using ObservabilityCollector.Core.Storage;
using ObservabilityCollector.Contracts.Models;
using Xunit;

namespace ObservabilityCollector.Core.Tests;

public class RingBufferTests
{
    [Fact]
    public void Add_ToEmptyBuffer_ReturnsOneItem()
    {
        // Arrange & Act
        var buffer = new RingBuffer<int>(10);
        buffer.Add(42);

        // Assert
        Assert.Equal(1, buffer.Count);
        Assert.Equal(new[] { 42 }, buffer.ToArray());
    }

    [Fact]
    public void Add_ToPartialBuffer_ReturnsItemsInOrder()
    {
        // Arrange & Act
        var buffer = new RingBuffer<int>(10);
        for (int i = 0; i < 5; i++) buffer.Add(i);

        // Assert
        Assert.Equal(5, buffer.Count);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, buffer.ToArray());
    }

    [Fact]
    public void Add_ExceedsCapacity_OverwritesOldest()
    {
        // Arrange & Act
        var buffer = new RingBuffer<int>(5);
        for (int i = 0; i < 7; i++) buffer.Add(i);

        // Assert - should have last 5 items: 2, 3, 4, 5, 6
        Assert.Equal(5, buffer.Count);
        Assert.Equal(new[] { 2, 3, 4, 5, 6 }, buffer.ToArray());
    }

    [Fact]
    public void Add_FilledThenMoreItems_OverwritesOldest()
    {
        // Arrange & Act
        var buffer = new RingBuffer<int>(5);
        for (int i = 0; i < 10; i++) buffer.Add(i);

        // Assert - should have last 5 items: 5, 6, 7, 8, 9
        Assert.Equal(5, buffer.Count);
        Assert.Equal(new[] { 5, 6, 7, 8, 9 }, buffer.ToArray());
    }

    [Fact]
    public void ToArrayNewestFirst_ReturnsNewestFirst()
    {
        // Arrange & Act
        var buffer = new RingBuffer<int>(5);
        for (int i = 0; i < 3; i++) buffer.Add(i);

        // Assert
        Assert.Equal(new[] { 2, 1, 0 }, buffer.ToArrayNewestFirst(10));
    }

    [Fact]
    public void GetLatest_LimitReturnslatestN()
    {
        // Arrange & Act
        var buffer = new RingBuffer<int>(10);
        for (int i = 0; i < 10; i++) buffer.Add(i);

        // Assert
        Assert.Equal(new[] { 5, 6, 7, 8, 9 }, buffer.GetLatest(5));
    }

    [Fact]
    public void Clear_EmptiesBuffer()
    {
        // Arrange
        var buffer = new RingBuffer<int>(10);
        for (int i = 0; i < 5; i++) buffer.Add(i);
        buffer.Clear();

        // Assert
        Assert.Equal(0, buffer.Count);
        Assert.Empty(buffer.ToArray());
    }

    [Fact]
    public void Add_LogEntryWithProperties_StoresCorrectly()
    {
        // Arrange
        var buffer = new RingBuffer<LogEntry>(10);
        var app = AppIdentity.CreateDefault("TestApp");
        var log = LogEntry.Info(app, "process-1", "Test message");

        // Act
        buffer.Add(log);

        // Assert
        Assert.Equal(1, buffer.Count);
        var items = buffer.ToArray();
        Assert.Equal("Test message", items[0].Message);
    }
}