#!/usr/bin/env bash
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."

latest_stable() {
    local package=$1 version
    version=$(curl --fail --silent --show-error --retry 2 "https://api.nuget.org/v3-flatcontainer/$package/index.json" |
        jq -er '[.versions[] | select(contains("-") | not)] | max_by(split(".") | map(tonumber))') || return 1
    if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
        echo "Invalid stable version for $package: $version" >&2
        return 1
    fi
    printf '%s\n' "$version"
}

stage=$(latest_stable cratis.stage.contracts)
screenplay=$(latest_stable cratis.screenplay)

perl - "$stage" "$screenplay" <<'PERL'
use strict;
use warnings;

my $path = 'Directory.Packages.props';
open my $input, '<:raw', $path or die "Cannot read $path: $!\n";
my $original = do { local $/; <$input> };
close $input or die "Cannot close $path: $!\n";
my $updated = $original;
my @changes;
for my $property ('StageVersion', 'ScreenplayVersion') {
    my $version = shift @ARGV;
    my $line = qr/^([ \t]*<\Q$property\E(?:[ \t][^>\r\n]*)?>)([0-9]+\.[0-9]+\.[0-9]+)(<\/\Q$property\E>[ \t]*\r?)$/m;
    my $count = $updated =~ s/$line/push(@changes, "$property: $2 -> $version") if $2 ne $version; "$1$version$3"/ge;
    die "Expected one $property pin in $path\n" unless $count == 1;
}

if ($updated ne $original) {
    open my $output, '>:raw', $path or die "Cannot write $path: $!\n";
    print {$output} $updated or die "Cannot write $path: $!\n";
    close $output or die "Cannot close $path: $!\n";
}
print "$_\n" for @changes;
PERL
