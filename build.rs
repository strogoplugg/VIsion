fn main() {
    if std::env::var("CARGO_CFG_TARGET_OS").unwrap_or_default() == "windows" {
        let mut res = winresource::WindowsResource::new();
        res.set_icon("assets/gta6.ico");
        res.set("ProductName", "VISION Launcher");
        res.set("FileDescription", "VISION Launcher (100% Native Rust, Liquid Glass v5, 120 FPS)");
        res.set("FileVersion", "4.0.0.0");
        res.set("ProductVersion", "4.0.0");
        if let Err(e) = res.compile() {
            println!("cargo:warning=winresource skipped: {}", e);
        }
    }
}
