#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Lang {
    Ru,
    En,
    Uk,
}

impl Lang {
    pub fn from_code(s: &str) -> Self {
        match s.to_ascii_lowercase().as_str() {
            "en" => Lang::En,
            "uk" | "ua" => Lang::Uk,
            _ => Lang::Ru,
        }
    }

    pub fn code(self) -> &'static str {
        match self {
            Lang::Ru => "ru",
            Lang::En => "en",
            Lang::Uk => "uk",
        }
    }
}

pub fn tr(lang: Lang, key: &str) -> &'static str {
    let idx = match lang {
        Lang::Ru => 0,
        Lang::En => 1,
        Lang::Uk => 2,
    };
    let pair: [&'static str; 3] = match key {
        "nav_play" => ["Играть", "Play", "Грати"],
        "nav_coop" => ["Играть вдвоем", "2-Player Co-op", "Грати вдвох"],
        "nav_split" => ["Split Screen", "Split Screen", "Split Screen"],
        "nav_host" => ["Свой сервер", "Host Server", "Свій сервер"],
        "nav_mods" => ["Моды", "Mods", "Моди"],
        "nav_friends" => ["Друзья", "Friends", "Друзі"],
        "nav_account" => ["Аккаунт", "Account", "Акаунт"],
        "nav_settings" => ["Настройки", "Settings", "Налаштування"],
        "nav_monitor" => ["Монитор", "Monitor", "Монітор"],

        "play_title" => ["Подключение и запуск GTA VI", "Connect & Launch GTA VI", "Підключення та запуск GTA VI"],
        "play_sub" => ["Одиночная игра, кооператив ViceTwice, префлайт-проверка и быстрый возврат", "Singleplayer, ViceTwice Co-op, preflight checklist & quick resume", "Одиночна гра, кооператив ViceTwice, перевірка готовності та повернення"],
        "btn_play" => ["▶  Играть", "▶  Play", "▶  Грати"],
        "btn_connect" => ["Подключиться", "Connect", "Підключитися"],
        "btn_resume" => ["Вернуться", "Resume", "Повернутися"],
        "host_addr" => ["Адрес хоста", "Host address", "Адреса хоста"],
        "this_pc_net" => ["Сеть этого ПК", "This PC network", "Мережа цього ПК"],
        "host_net" => ["Сеть хоста", "Host network", "Мережа хоста"],
        "ready_to_launch" => ["Готов к запуску", "Ready to launch", "Готовий до запуску"],
        "not_checked" => ["Не проверено", "Not checked", "Не перевірено"],
        "pc_reachable" => ["Компьютер доступен", "PC reachable", "Комп'ютер доступний"],
        "service_responds" => ["Служба отвечает", "Service responds", "Служба відповідає"],
        "game_confirmed" => ["Игровое подключение подтверждено", "Game connection confirmed", "Ігрове підключення підтверджено"],
        "session_active" => ["Активная сессия", "Active session", "Активна сесія"],
        "session_idle" => ["Игра не запущена", "Game not running", "Гра не запущена"],

        "resume_title" => ["Продолжить прошлую сессию", "Resume Last Session", "Продовжити минулу сесію"],
        "friends_room_title" => ["Комната друзей", "Friends Room", "Кімната друзів"],
        "streamer_on" => ["Стример: ВКЛ", "Streamer: ON", "Стрімер: УВІМК"],
        "streamer_off" => ["Стример: ВЫКЛ", "Streamer: OFF", "Стрімер: ВИМК"],
        "upd_check" => ["↻  Проверить обновления", "↻  Check updates", "↻  Перевірити оновлення"],
        "upd_cancel" => ["Отмена", "Cancel", "Скасувати"],
        "upd_idle" => ["Обновления: GitHub (HTTPS)", "Updates: GitHub (HTTPS)", "Оновлення: GitHub (HTTPS)"],

        "recovery_title" => ["Центр восстановления", "Recovery Center", "Центр відновлення"],
        "privacy_title" => ["Приватность профиля", "Profile Privacy", "Приватність профілю"],
        "graphics_title" => ["Графика и производительность GTA VI", "GTA VI Graphics & Performance", "Графіка та продуктивність GTA VI"],
        "saves_title" => ["Сохранения и диагностика", "Saves & Diagnostics", "Збереження та діагностика"],
        "monitor_title" => ["VISION Monitor — сеть и железо в реальном времени", "VISION Monitor — Real-time Network & Hardware", "VISION Monitor — мережа та залізо в реальному часі"],
        "low_effects" => ["Облегчённый режим эффектов Liquid Glass", "Lightweight Liquid Glass mode", "Полегшений режим ефектів Liquid Glass"],
        "lens_editor" => ["Линза Liquid Glass", "Liquid Glass Lens", "Лінза Liquid Glass"],
        "exit_app" => ["Выйти", "Exit", "Вийти"],
        _ => ["", "", ""],
    };
    pair[idx]
}

pub fn pick<'a>(lang: Lang, ru: &'a str, en: &'a str, uk: &'a str) -> &'a str {
    match lang {
        Lang::Ru => ru,
        Lang::En => en,
        Lang::Uk => uk,
    }
}
