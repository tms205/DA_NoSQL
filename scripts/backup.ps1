param([string]$OutputDirectory = "backups")
$ErrorActionPreference = "Stop"
$resolved = Join-Path (Get-Location) $OutputDirectory
New-Item -ItemType Directory -Force -Path $resolved | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
docker compose exec -T mongodb mongodump --db vietfilm --archive="/tmp/mongodb-$stamp.archive"
docker compose cp "mongodb:/tmp/mongodb-$stamp.archive" (Join-Path $resolved "mongodb-$stamp.archive")
docker compose exec -T mongodb rm "/tmp/mongodb-$stamp.archive"
docker compose exec -T redis redis-cli BGSAVE | Out-Null
docker compose cp redis:/data/dump.rdb (Join-Path $resolved "redis-$stamp.rdb")
docker compose exec -T cassandra nodetool snapshot -t "vietfilm-$stamp" vietfilm
Write-Host "Đã sao lưu MongoDB và Redis tại $resolved. Cassandra đã snapshot trong volume. Neo4j được đồng bộ tự động từ MongoDB khi khởi động ứng dụng C# VietFilm."
