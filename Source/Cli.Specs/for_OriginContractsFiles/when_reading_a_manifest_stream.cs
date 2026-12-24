// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_OriginContractsFiles;

public class when_reading_a_manifest_stream : Specification
{
    const int Limit = 1024 * 1024;

    [Fact]
    public async Task should_accept_exactly_the_limit()
    {
        await using var stream = new MemoryStream(new byte[Limit]);

        (await OriginContractsFiles.Read(stream, CancellationToken.None))!.Length.ShouldEqual(Limit);
    }

    [Fact]
    public async Task should_refuse_one_byte_more()
    {
        await using var stream = new MemoryStream(new byte[Limit + 1]);

        (await OriginContractsFiles.Read(stream, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task should_stop_one_byte_past_the_limit_when_the_stream_keeps_growing()
    {
        await using var stream = new GrowingStream();

        (await OriginContractsFiles.Read(stream, CancellationToken.None)).ShouldBeNull();
        stream.RequestedBytes.ShouldEqual(Limit + 1);
    }

    sealed class GrowingStream : MemoryStream
    {
        public int RequestedBytes { get; private set; }

        public override long Length => 1;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            RequestedBytes += buffer.Length;
            buffer.Span.Clear();
            return ValueTask.FromResult(buffer.Length);
        }
    }
}
