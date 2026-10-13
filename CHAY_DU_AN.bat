@echo off
chcp 65001 >nul
echo ===================================================
echo        KHOI DONG HE THONG VIETFILM (4 NOSQL)
echo ===================================================
echo.
echo 1. Dang kiem tra va khoi chay cac container Docker...
echo (Bao gom: MongoDB, Redis, Cassandra, Neo4j va Web App)
echo.

docker compose up -d --build

if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [LOI] Khong the ket noi den Docker!
    echo Vui long mo ung dung Docker Desktop tren Windows truoc, sau do chay lai file nay.
    echo.
    pause
    exit /b
)

echo.
echo ===================================================
echo [THANH CONG] He thong da khoi dong thanh cong!
echo.
echo - Trang web:      http://localhost:3000
echo - Tai khoan Admin: admin (hoac admin@vietfilm.vn)
echo - Mat khau Admin:  Admin@123
echo - Quan ly du lieu: http://localhost:3000/admin/du-lieu
echo - Giam sat NoSQL:  http://localhost:3000/admin/he-thong
echo ===================================================
echo.
echo Dang tu dong mo trinh duyet...
timeout /t 3 >nul
start http://localhost:3000
pause
