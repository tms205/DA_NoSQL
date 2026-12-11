param(
    [Parameter(Mandatory=$true)][string]$MongoArchive,
    [string]$RedisRdb = "",
    [string]$CassandraDir = ""
)
$ErrorActionPreference = "Stop"

# 1. Restore MongoDB
$archive = (Resolve-Path -LiteralPath $MongoArchive).Path
docker compose cp $archive mongodb:/tmp/vietfilm-restore.archive
docker compose exec -T mongodb mongorestore --archive=/tmp/vietfilm-restore.archive --drop
docker compose exec -T mongodb rm /tmp/vietfilm-restore.archive
Write-Host "[OK] Đã phục hồi MongoDB từ $archive."

# 2. Restore Redis (tùy chọn khi truyền -RedisRdb)
if (-not [string]::IsNullOrWhiteSpace($RedisRdb)) {
    $rdb = (Resolve-Path -LiteralPath $RedisRdb).Path
    docker compose stop redis
    docker compose cp $rdb redis:/data/dump.rdb
    docker compose start redis
    Write-Host "[OK] Đã phục hồi Redis từ $rdb."
}

# 3. Restore Cassandra 3 bảng CSV (tùy chọn khi truyền -CassandraDir)
if (-not [string]::IsNullOrWhiteSpace($CassandraDir)) {
    $cDir = (Resolve-Path -LiteralPath $CassandraDir).Path
    foreach ($tbl in @("activity_by_user", "activity_by_month", "views_by_movie")) {
        $csv = Join-Path $cDir "$tbl.csv"
        if (Test-Path -LiteralPath $csv) {
            docker compose cp $csv "cassandra:/tmp/$tbl.csv"
            docker compose exec -T cassandra cqlsh -e "COPY vietfilm.$tbl FROM '/tmp/$tbl.csv' WITH HEADER = TRUE" | Out-Null
            docker compose exec -T cassandra rm -f "/tmp/$tbl.csv"
        }
    }
    Write-Host "[OK] Đã phục hồi Cassandra từ $cDir."
}

Write-Host "Lưu ý: Để tái đồng bộ toàn bộ đồ thị Neo4j từ MongoDB sau phục hồi CLI, hãy dùng chức năng Khôi phục snapshot tại /admin/du-lieu."
