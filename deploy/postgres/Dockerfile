# syntax=docker/dockerfile:1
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
FROM postgis/postgis:17-3.5

ARG WALG_VERSION=v3.0.9
ARG WALG_ASSET=wal-g-pg-20.04-amd64
ARG WALG_SHA256=51ec330530f98fc3eb4f008fa539d291a2cac51e7076b256472862e45ceff0bd

ADD --checksum=sha256:${WALG_SHA256} https://github.com/wal-g/wal-g/releases/download/${WALG_VERSION}/${WALG_ASSET}.tar.gz /tmp/wal-g.tar.gz
RUN tar -xzf /tmp/wal-g.tar.gz -C /tmp \
    && install -m 0755 /tmp/${WALG_ASSET} /usr/local/bin/wal-g \
    && rm /tmp/wal-g.tar.gz /tmp/${WALG_ASSET} \
    && wal-g --version

COPY --chmod=0755 walg-daily-backup.sh /usr/local/bin/walg-daily-backup
