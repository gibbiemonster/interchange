#!/bin/sh
# Copyright 2026 gibbiemonster
#
# Licensed under the Apache License, Version 2.0 (the "License");
# you may not use this file except in compliance with the License.
# You may obtain a copy of the License at
#
#     http://www.apache.org/licenses/LICENSE-2.0
#
# Unless required by applicable law or agreed to in writing, software
# distributed under the License is distributed on an "AS IS" BASIS,
# WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
# See the License for the specific language governing permissions and
# limitations under the License.
set -u

hour="${WALG_BACKUP_HOUR_UTC:-3}"
retain="${WALG_RETAIN_FULL:-7}"

while :; do
    now=$(date -u +%s)
    next=$(( now / 86400 * 86400 + hour * 3600 ))
    [ "$next" -le "$now" ] && next=$(( next + 86400 ))
    sleep $(( next - now ))

    if wal-g backup-push "$PGDATA"; then
        wal-g delete retain FULL "$retain" --confirm || echo "Check wal-g delete; it failed" >&2
    else
        echo "Check wal-g backup-push; it failed" >&2
    fi
done
