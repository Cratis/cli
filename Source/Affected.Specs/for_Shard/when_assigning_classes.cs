// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Affected.for_Shard;

public class when_assigning_classes : Specification
{
    const int Count = 4;
    string[] _classes;
    int[] _owners;
    int[] _sizes;

    void Establish() => _classes = [.. Enumerable.Range(0, 2000).Select(index => $"Product.Orders.for_Order{index % 50}.when_changing_{index}")];

    void Because()
    {
        var shards = Enumerable.Range(1, Count).Select(index => new Shard(index, Count)).ToArray();
        _owners = [.. _classes.Select(name => shards.Count(shard => shard.Owns(name)))];
        _sizes = [.. shards.Select(shard => _classes.Count(shard.Owns))];
    }

    [Fact] void should_give_every_class_to_exactly_one_shard() => _owners.All(owners => owners == 1).ShouldBeTrue();
    [Fact] void should_spread_the_classes_over_every_shard() => _sizes.All(size => size > 2000 / Count / 2).ShouldBeTrue();

    [Fact] void should_assign_a_name_the_same_way_on_every_machine() => new Shard(3, 4).Owns("Product.Orders.for_Order.when_placing").ShouldEqual(Hash("Product.Orders.for_Order.when_placing") % 4 == 2);

    static uint Hash(string text)
    {
        var hash = 2166136261u;
        foreach (var value in System.Text.Encoding.UTF8.GetBytes(text))
        {
            hash = (hash ^ value) * 16777619u;
        }

        return hash;
    }
}
