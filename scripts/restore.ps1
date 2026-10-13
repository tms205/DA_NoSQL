param([Parameter(Mandatory=$true)][string]$MongoArchive)
$ErrorActionPreference = "Stop"
$archive = (Resolve-Path -LiteralPath $MongoArchive).Path
docker compose cp $archive mongodb:/tmp/vietfilm-restore.archive
docker compose exec -T mongodb mongorestore --archive=/tmp/vietfilm-restore.archive --drop
docker compose exec -T mongodb rm /tmp/vietfilm-restore.archive
Write-Host "Đã phục hồi MongoDB từ $archive. Khởi động lại ứng dụng VietFilm để tự động đồng bộ lại đồ thị Neo4j."
