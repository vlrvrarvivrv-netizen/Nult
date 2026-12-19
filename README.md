# Nult

## Glow 1.2

Локальный чат на русском для Windows x64. Интерфейс использует WebView2, генерация работает через llama.cpp b6500 с Vulkan или на CPU.

![Окно Nult Glow](Nult-Glow.png)

## Установка

Закройте предыдущую версию Nult. Запустите Nult-Glow-1.2-Setup.exe из Releases. Оставьте 4,2 ГБ свободного места. Без локальной модели приложение загрузит 1,93 ГБ с Hugging Face и применит веса из bin/nult.norm. Готовую модель Nult-Glow-3B.gguf из релиза можно заранее положить в %LOCALAPPDATA%\NultData под именем coder.gguf. Не заменяйте собственные файлы без резервной копии.

## Сборка

Для Windows x64 нужны .NET Framework 4.8, PowerShell 5.1 и NSIS 3 в стандартной папке. Запустите .\build.ps1 в PowerShell. Скрипт скачивает зависимости и создаёт Nult-Glow-1.2-Setup.exe. Сборка на Windows не проверена. Исходный установщик собран под Linux через Mono и NSIS. Старые версии исходников лежат в legacy.

## Веса и данные

База — Qwen2.5-Coder-3B-Instruct-abliterated-Q4_K_M от bartowski. Условия использования приведены в bin/LICENSE-Qwen и bin/Notice.txt.

В upload находятся три исходных файла, всего 15 300 строк. Для эксперимента отобрано 130 примеров после фильтрации и удаления повторов внутри каждого файла. Обучены только 2048 коэффициентов последней нормализации на 104 примерах. На 26 отложенных примерах средняя ошибка по токенам снизилась с 1,3658 до 1,3545. Точность изменилась с 70,00% до 70,03%. Результаты относятся только к этой выборке.

Для повторения эксперимента в Linux установите numpy и gguf. Положите исходный GGUF под именем model в корень проекта и распакуйте Linux-версию llama.cpp b6500 в linux с сохранением пути build/bin. Выполните из корня проекта в чистой копии по порядку следующие команды.

    python training/weights.py
    bash training/emb.sh
    python training/train.py train
    python training/continue.py train
    python training/continue.py 130

Последняя команда перезаписывает bin/nult.norm. Для теста интерфейса установите Playwright и Chromium и запустите python tests/ui.py. Тест использует имитацию обмена с WebView2. Для проверки модели положите готовый GGUF в корень под именем tuned и выполните bash tests/model.sh.

SHA-256 модели 1.2 — d7ac54fc3ddc41d0024f44f798f142654105862521c9f18ce250d5d5e75a0784.
