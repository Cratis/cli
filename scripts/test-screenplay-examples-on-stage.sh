#!/usr/bin/env bash
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.
#
# Verifies the packed CLI's Screenplay guide and record scaffold on the Stage it bundles.
#
# usage: test-screenplay-examples-on-stage.sh <nupkg-feed> <package-version>
# exit:  0 every assertion passed, 1 an assertion failed, 2 the check could not run.
set -uo pipefail

if [[ $# -ne 2 ]]; then
    echo "Usage: $0 <nupkg-feed> <package-version>" >&2
    exit 2
fi

could_not_run() {
    echo "could not run: $1" >&2
    exit 2
}

script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
helper="$script_dir/ci/screenplay-examples.mjs"
feed=$(cd -- "$1" && pwd -P) || could_not_run "no feed directory at $1"
version=$2
[[ -f "$feed/Cratis.Cli.$version.nupkg" ]] || could_not_run "the packed CLI was not found at $feed/Cratis.Cli.$version.nupkg"
for tool in dotnet node docker; do
    command -v "$tool" >/dev/null || could_not_run "'$tool' is not on PATH"
done
docker info >/dev/null || could_not_run "Docker is not available"

temp_root=$(cd -- "${TMPDIR:-/tmp}" && pwd -P) || could_not_run "could not resolve the temporary directory"
work_root=$(mktemp -d "$temp_root/cratis-cli-examples.XXXXXX") || could_not_run "could not create a temporary workspace"
out="$work_root/results"
# Invoked by the EXIT trap, including on an early setup failure.
# shellcheck disable=SC2329
cleanup() {
    local status=$?
    if [[ -n "${CRATIS_EXAMPLES_RESULTS:-}" && -d "$out" ]]; then
        if ! mkdir -p "$CRATIS_EXAMPLES_RESULTS" || ! cp -R "$out/." "$CRATIS_EXAMPLES_RESULTS/"; then
            echo "could not retain the Stage example reports" >&2
            [[ $status -ne 0 ]] || status=2
        fi
    fi
    rm -rf "$work_root"
    exit "$status"
}
trap cleanup EXIT
mkdir "$out" || could_not_run "could not create the results directory"

export CRATIS_NO_UPDATE_CHECK=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NO_COLOR=1 TERM=dumb

tool_config="$work_root/tool-nuget.config"
cat >"$tool_config" <<EOF || could_not_run "could not write the NuGet configuration"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="sentinel" value="$feed" />
  </packageSources>
</configuration>
EOF

echo "== Installing Cratis.Cli $version"
dotnet tool install Cratis.Cli --tool-path "$work_root/tool" --version "$version" --configfile "$tool_config" >/dev/null \
    || could_not_run "the packed CLI did not install"
cratis="$work_root/tool/cratis"

stage_containers() {
    docker ps -a --filter name=cratis-stage- --no-trunc --format '{{.ID}} {{.Names}}'
}

check_cleanup() {
    local folder=$1 before=$2 after id name source leaked=0
    after=$(stage_containers) || return 1
    while read -r id name; do
        [[ -n "$id" ]] || continue
        [[ $'\n'"$before"$'\n' == *$'\n'"$id "* ]] && continue
        # Another run may start after the snapshot. Only remove containers mounted to this model's unique workspace.
        if ! source=$(docker container inspect --format '{{range .Mounts}}{{if eq .Destination "/eventmodel"}}{{.Source}}{{end}}{{end}}' "$id"); then
            leaked=1
            continue
        fi
        [[ "$source" == "$folder" ]] || continue
        echo "FAIL Stage container $name was left behind" >&2
        leaked=1
        docker rm -f "$id" >/dev/null || echo "could not remove the leaked Stage container $name" >&2
    done <<< "$after"
    return "$leaked"
}

verify() {
    local label=$1 folder=$2 before run_exit=0 check_exit=0 cleanup_exit=0 summary
    shift 2
    local check_args=()
    if [[ ${1:-} == --smoke ]]; then
        check_args=(--smoke)
        shift
    fi

    before=$(stage_containers) || could_not_run "could not list Stage containers before verifying $label"
    "$cratis" run "$folder" --verify -o json --timeout 300 "$@" >"$out/$label.json" 2>"$out/$label.err" || run_exit=$?
    check_cleanup "$folder" "$before" || cleanup_exit=$?
    summary=$(node "$helper" check --report "$out/$label.json" --name "$label" ${check_args[@]+"${check_args[@]}"}) || check_exit=$?
    if [[ $run_exit -ne 0 || $check_exit -ne 0 || $cleanup_exit -ne 0 ]]; then
        echo "FAIL $label (cratis exited $run_exit, report check $check_exit, container check $cleanup_exit)" >&2
        tail -30 "$out/$label.err" >&2
        return 1
    fi
    printf '%s\n' "$summary"
}

failed=0
mkdir "$work_root/models" || could_not_run "could not create the model directory"
if ! "$cratis" screenplay guide -o json >"$work_root/guide.json"; then
    echo "FAIL cratis screenplay guide could not write the guide JSON" >&2
    failed=1
elif ! guide_folders=$(node "$helper" extract --guide "$work_root/guide.json" --out "$work_root/models"); then
    failed=1
else
    guide=0
    while IFS= read -r folder; do
        guide=$((guide + 1))
        label=guide
        [[ $guide -eq 1 ]] || label="guide-$guide"
        verify "$label" "$folder" || failed=1
    done <<< "$guide_folders"
fi

scaffold="$work_root/models/scaffold"
mkdir "$scaffold" || could_not_run "could not create the scaffold directory"
if "$cratis" screenplay scaffold records Room name:String capacity:Int --folder "$scaffold" -o plain && [[ -f "$scaffold/application.play" ]]; then
    verify scaffold "$scaffold" --smoke --verify-command AddRoom --verify-args '{"name":"Cedar","capacity":12}' --verify-query AllRooms || failed=1
else
    echo "FAIL cratis screenplay scaffold records did not write application.play" >&2
    failed=1
fi
exit "$failed"
