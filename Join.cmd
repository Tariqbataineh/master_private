@echo off
cd /d "%~dp0"
copy /b "Wusool-Delivery.zip.001"+"Wusool-Delivery.zip.002"+"Wusool-Delivery.zip.003"+"Wusool-Delivery.zip.004"+"Wusool-Delivery.zip.005"+"Wusool-Delivery.zip.006" Wusool-Delivery.zip
certutil -hashfile Wusool-Delivery.zip SHA256
echo Expected: e9a8e5b1ef8e0199e667f4b5d89db5ab59901cb1619e443227fea9aad587b362
pause
