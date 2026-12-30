# Vendored GTFS Realtime protocol

`gtfs-realtime.proto` is copied **verbatim** (Apache-2.0 header included) from
<https://github.com/google/transit/blob/master/gtfs-realtime/proto/gtfs-realtime.proto>,
at commit `474750a163088673df718838d4a1bb093391f9af` (2026-08-17),
sha256 `8feff2c5499e0ff08777e203e49ef702e07be0a8376b8bb2126add311a709299`.

Do not edit it. Grpc.Tools compiles it at build time (`<Protobuf>` item in `Interchange.Infrastructure.csproj`,
messages only, `Access="Internal"`) into the C# namespace **`TransitRealtime`** (from `package transit_realtime`).
Vendor extensions (e.g. NYCT) go in their own `.proto` files next to this one.

To update: download the file again, replace it, update the commit and sha256 above, rebuild.
