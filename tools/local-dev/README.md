# Yerel geliştirme modu

`Start-Local-Development.cmd` dosyasını çalıştırmak şu üç bileşeni yalnızca bu bilgisayarda başlatır:

- Server: `http://127.0.0.1:5080`
- Agent: gerçek yerel bilgisayar telemetrisi, 5 saniyede bir
- Admin: yerel Server verisi, 1 saniyede bir yenileme

İlk çalıştırmada solution Debug olarak derlenir. Bu mod Windows Service kurmaz,
üretim `appsettings.json` dosyalarını değiştirmez ve DC01/CLIENT makinelerine
bağlanmaz.

Tüm yerel süreçleri kapatmak için `Stop-Local-Development.cmd` dosyasını
çalıştırın. Başlatılan süreçlerin kimlikleri git tarafından izlenmeyen
`artifacts/local-dev/processes.json` dosyasında tutulur.

`Start-Local-Development-With-Simulators.cmd` ek olarak `CLIENT01` ve
`CLIENT02` isimli iki simüle cihaz gönderir. CLIENT01 normal, CLIENT02 dikkat
durumundadır; ikisi de her 5 saniyede yeni telemetri üretir. Bu veriler yalnız
yerel `127.0.0.1` Server'a gider ve gerçek Agent/VM yerine geçmez.
