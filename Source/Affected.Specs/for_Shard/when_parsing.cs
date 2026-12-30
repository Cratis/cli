// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected.for_Shard;

public class when_parsing : Specification
{
    [Fact] void should_read_the_index_and_the_count() => Shard.Parse("2/4").ShouldEqual(new Shard(2, 4));
    [Fact] void should_not_split_a_single_shard() => Shard.Parse("1/1").Splits.ShouldBeFalse();
    [Fact] void should_split_several_shards() => Shard.Parse("1/2").Splits.ShouldBeTrue();

    [Theory]
    [InlineData("0/4")]
    [InlineData("5/4")]
    [InlineData("2")]
    [InlineData("2/")]
    [InlineData("-1/4")]
    [InlineData("a/b")]
    [InlineData("1/2/3")]
    void should_refuse_anything_that_is_not_an_index_within_a_count(string text) =>
        Assert.Throws<ArgumentException>(() => Shard.Parse(text));
}
