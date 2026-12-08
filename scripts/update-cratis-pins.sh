#!/usr/bin/env bash
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."

latest_stable() {
    local package=$1
    curl --fail --silent --show-error --retry 2 "https://api.nuget.org/v3-flatcontainer/$package/index.json" |
        jq -er --arg package "$package" '
            [.versions[] | select(contains("-") | not) |
                if test("\\A(0|[1-9][0-9]*)(\\.(0|[1-9][0-9]*)){2}\\z") then .
                else error("Invalid stable version for \($package): \(.)") end] |
            max_by(split(".") | map([length, .]))'
}

stage=$(latest_stable cratis.stage.contracts)
screenplay=$(latest_stable cratis.screenplay)

perl - "$stage" "$screenplay" <<'PERL'
use strict;
use warnings;

my ($stage, $screenplay) = @ARGV;
my $version = qr/[0-9]+\.[0-9]+\.[0-9]+/;
my %originals;
my %updates;
my @changes;

sub read_file {
    my ($path) = @_;
    open my $input, '<:raw', $path or die "Cannot read $path: $!\n";
    my $content = do { local $/; <$input> };
    close $input or die "Cannot close $path: $!\n";
    $originals{$path} = $content;
    return $content;
}

my $props = 'Directory.Packages.props';
my $updated = read_file($props);
for my $pin (['StageVersion', $stage], ['ScreenplayVersion', $screenplay]) {
    my ($property, $next) = @$pin;
    my $line = qr/^([ \t]*<\Q$property\E(?:[ \t][^>\r\n]*)?>)($version)(<\/\Q$property\E>[ \t]*\r?)$/m;
    my $count = $updated =~ s/$line/push(@changes, "$property: $2 -> $next") if $2 ne $next; "$1$next$3"/ge;
    die "Expected one $property pin in $props\n" unless $count == 1;
}
$updates{$props} = $updated;

sub update_page {
    my ($file, @slots) = @_;
    my $path = "Documentation/reference/$file";
    my $content = read_file($path);
    for my $slot (@slots) {
        my ($before, $after, $next) = @$slot;
        my $count = $content =~ s/(\Q$before\E)$version(\Q$after\E)/$1$next$2/g;
        die "Expected one version between '$before' and '$after' in $path\n" unless $count == 1;
    }
    $updates{$path} = $content;
}

update_page('run.md',
    ['Default: `', '`, the Stage version', $stage],
    ['"image": "cratis/stage:', '"', $stage]);
update_page('screenplay-mcp.md',
    ['embedded Screenplay ', ' Model Context Protocol', $screenplay],
    ['bundled Stage ', ' renderer', $stage]);
update_page('screenplay.md',
    ['CLI bundles Screenplay ', ' (including its MCP server)', $screenplay],
    ['its MCP server), Stage ', ', the Axon renderer', $stage],
    ['Stage ', ' renders a single project', $stage],
    ['`cratis/stage:', '` image', $stage],
    ['The Stage ', ' container compiles', $stage]);

for my $path (sort keys %updates) {
    next if $updates{$path} eq $originals{$path};
    open my $output, '>:raw', $path or die "Cannot write $path: $!\n";
    print {$output} $updates{$path} or die "Cannot write $path: $!\n";
    close $output or die "Cannot close $path: $!\n";
}
print "$_\n" for @changes;
PERL
