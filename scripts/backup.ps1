param([string]$OutputDirectory = "backups")
$ErrorActionPreference = "Stop"
$resolved = Join-Path (Get-Location) $OutputDirectory
New-Item -ItemType Directory -Force -Path $resolved | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"

# 1. MongoDB: mongodump archive
docker compose exec -T mongodb mongodump --db vietfilm --archive="/tmp/mongodb-$stamp.archive"
docker compose cp "mongodb:/tmp/mongodb-$stamp.archive" (Join-Path $resolved "mongodb-$stamp.archive")
docker compose exec -T mongodb rm "/tmp/mongodb-$stamp.archive"

# 2. Redis: synchronous SAVE to avoid BGSAVE race condition before copying dump.rdb
docker compose exec -T redis redis-cli SAVE | Out-Null
docker compose cp redis:/data/dump.rdb (Join-Path $resolved "redis-$stamp.rdb")

# 3. Cassandra: nodetool snapshot + CSV export for all 3 time-series tables
docker compose exec -T cassandra nodetool snapshot -t "vietfilm-$stamp" vietfilm | Out-Null
$cassDir = Join-Path $resolved "cassandra-$stamp"
New-Item -ItemType Directory -Force -Path $cassDir | Out-Null
foreach ($tbl in @("activity_by_user", "activity_by_month", "views_by_movie")) {
    docker compose exec -T cassandra cqlsh -e "COPY vietfilm.$tbl TO '/tmp/$tbl.csv' WITH HEADER = TRUE" | Out-Null
    docker compose cp "cassandra:/tmp/$tbl.csv" (Join-Path $cassDir "$tbl.csv")
    docker compose exec -T cassandra rm -f "/tmp/$tbl.csv"
}

# 4. Neo4j: export graph snapshot stats & Cypher node/edge summary via cypher-shell
$neoUser = if ($env:NEO4J_USER) { $env:NEO4J_USER } else { "neo4j" }
$neoPass = if ($env:NEO4J_PASSWORD) { $env:NEO4J_PASSWORD } else { "change-me-neo4j" }
$neoOut = Join-Path $resolved "neo4j-$stamp.txt"
docker compose exec -T neo4j cypher-shell -u $neoUser -p $neoPass "MATCH (m:Movie) OPTIONAL MATCH (m)-[r]-(n) RETURN m.id AS movieId, m.title AS title, type(r) AS rel, labels(n) AS targetLabels, coalesce(n.name, n.id) AS target;" > $neoOut

Write-Host "Đã sao lưu đủ 4 CSDL NoSQL tại ${resolved}:"
Write-Host " - MongoDB  : mongodb-$stamp.archive"
Write-Host " - Redis    : redis-$stamp.rdb"
Write-Host " - Cassandra: cassandra-$stamp/*.csv (+ nodetool snapshot vietfilm-$stamp)"
Write-Host " - Neo4j    : neo4j-$stamp.txt (đồ thị có thể tái tạo đầy đủ từ MongoDB qua BackupService)"
