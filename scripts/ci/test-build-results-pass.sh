#!/usr/bin/env bash
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

set -euo pipefail

script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)

render_ids=(rendered-react packaged-placement-and-axon application-shell)

# assert_pass <name> <pass|fail> <render-required> <json> [extensions-required]
assert_pass() {
    local name=$1 expected=$2 required=$3 json=$4 extensions_required=${5-true} status=0
    printf '%s' "$json" | bash "$script_dir/build-results-pass.sh" "$required" "$extensions_required" "${render_ids[@]}" > /dev/null 2>&1 || status=$?
    local actual=error
    case "$status" in
        0) actual=pass ;;
        1) actual=fail ;;
    esac
    if [[ "$actual" != "$expected" ]]; then
        printf 'FAIL %s: expected %s, got %s (exit %s)\n' "$name" "$expected" "$actual" "$status" >&2
        exit 1
    fi
    printf 'PASS %s\n' "$name"
}

all_success='{"build-pack":{"result":"success"},"specs":{"result":"success"},"rendered-react":{"result":"success"},"packaged-placement-and-axon":{"result":"success"},"application-shell":{"result":"success"}}'
render_skipped='{"build-pack":{"result":"success"},"specs":{"result":"success"},"rendered-react":{"result":"skipped"},"packaged-placement-and-axon":{"result":"success"},"application-shell":{"result":"skipped"}}'
all_render_skipped='{"build-pack":{"result":"success"},"specs":{"result":"success"},"rendered-react":{"result":"skipped"},"packaged-placement-and-axon":{"result":"skipped"},"application-shell":{"result":"skipped"}}'
pack_failed='{"build-pack":{"result":"failure"},"specs":{"result":"skipped"},"rendered-react":{"result":"skipped"},"packaged-placement-and-axon":{"result":"skipped"},"application-shell":{"result":"skipped"}}'
specs_cancelled='{"build-pack":{"result":"success"},"specs":{"result":"cancelled"},"rendered-react":{"result":"success"},"packaged-placement-and-axon":{"result":"success"},"application-shell":{"result":"success"}}'
specs_skipped='{"build-pack":{"result":"success"},"specs":{"result":"skipped"},"rendered-react":{"result":"success"},"packaged-placement-and-axon":{"result":"success"},"application-shell":{"result":"success"}}'
extra_skipped='{"build-pack":{"result":"success"},"specs":{"result":"success"},"rendered-react":{"result":"success"},"packaged-placement-and-axon":{"result":"success"},"application-shell":{"result":"success"},"extra":{"result":"skipped"}}'
render_failed='{"build-pack":{"result":"success"},"specs":{"result":"success"},"rendered-react":{"result":"failure"},"packaged-placement-and-axon":{"result":"success"},"application-shell":{"result":"success"}}'
render_missing='{"build-pack":{"result":"success"},"specs":{"result":"success"},"rendered-react":{"result":"success"},"application-shell":{"result":"success"}}'
no_result='{"build-pack":{"result":"success"},"specs":{"result":"success"},"rendered-react":{},"packaged-placement-and-axon":{"result":"success"},"application-shell":{"result":"success"}}'

with_extensions() {
    local success='{"result":"success"}'
    jq -c --argjson extensions "${2-$success}" '. + {"generated-extensions": $extensions}' <<< "$1"
}

assert_pass 'everything succeeded, required' pass true "$(with_extensions "$all_success")"
assert_pass 'render jobs skipped, not required' pass false "$(with_extensions "$render_skipped")"
assert_pass 'all render jobs skipped, not required' pass false "$(with_extensions "$all_render_skipped")"
assert_pass 'render job succeeded, not required' pass false "$(with_extensions "$all_success")"
assert_pass 'render job skipped, required' fail true "$(with_extensions "$render_skipped")"
assert_pass 'pack failed, rest skipped' fail true "$(with_extensions "$pack_failed" '{"result":"skipped"}')"
assert_pass 'pack failed, not required' fail false "$(with_extensions "$pack_failed" '{"result":"skipped"}')" false
assert_pass 'specs cancelled' fail true "$(with_extensions "$specs_cancelled")"
assert_pass 'specs skipped, not required' fail false "$(with_extensions "$specs_skipped")"
assert_pass 'unknown job skipped' fail false "$(with_extensions "$extra_skipped")"
assert_pass 'render job failed, not required' fail false "$(with_extensions "$render_failed")"
assert_pass 'required is empty' fail '' "$(with_extensions "$render_skipped")"
assert_pass 'required is maybe' fail maybe "$(with_extensions "$render_skipped")"
assert_pass 'required is uppercase false' fail FALSE "$(with_extensions "$render_skipped")"
assert_pass 'empty stdin' fail true ''
assert_pass 'invalid JSON' fail true 'not json'
assert_pass 'JSON is not an object' fail true '[]'
assert_pass 'empty object' fail false '{}'
assert_pass 'named render job missing from needs' fail true "$(with_extensions "$render_missing")"
assert_pass 'job without a result' fail true "$(with_extensions "$no_result")"

extensions_skipped=$(with_extensions "$all_success" '{"result":"skipped"}')
assert_pass 'extensions succeeded, not required' pass true "$(with_extensions "$all_success")" false
assert_pass 'extensions skipped, not required' pass true "$extensions_skipped" false
assert_pass 'extensions skipped, required even when render is not required' fail false "$extensions_skipped" true
assert_pass 'render skipped, required even when extensions are not required' fail true "$(with_extensions "$render_skipped" '{"result":"skipped"}')" false
assert_pass 'both legs skipped, neither required' pass false "$(with_extensions "$all_render_skipped" '{"result":"skipped"}')" false

for flag in '' maybe FALSE; do
    assert_pass "extensions skipped with missing or unknown required flag '$flag'" fail false "$extensions_skipped" "$flag"
done
for flag in true false; do
    assert_pass "extensions job missing, required=$flag" fail true "$all_success" "$flag"
    for result in '"failure"' '"cancelled"' '"maybe"' '"skipped\n"'; do
        assert_pass "extensions result $result, required=$flag" fail true "$(with_extensions "$all_success" "{\"result\":$result}")" "$flag"
    done
    assert_pass "extensions result missing, required=$flag" fail true "$(with_extensions "$all_success" '{}')" "$flag"
done
