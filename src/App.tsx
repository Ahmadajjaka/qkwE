import { Monitor, Smartphone, Wifi, ShieldCheck, Database, GitBranch } from 'lucide-react';

export default function App() {
  const deliverables = [
    {
      icon: Monitor,
      title: 'تطبيق Windows المركزي (.NET 10 WPF)',
      detail: 'شاشة بداية هندسية، تهيئة المدير الأول، لوحة تحكم حية، وإعدادات الاتصال والشبكة مع Windows Mobile Hotspot.',
    },
    {
      icon: Database,
      title: 'خادم محلي مدمج وقاعدة SQLite مركزية',
      detail: 'ASP.NET Core API + SignalR + بث اكتشاف LAN (UDP) + وضع WAL + حارس منع التكرار Idempotency.',
    },
    {
      icon: Smartphone,
      title: 'تطبيق Android المرتبط (Kotlin + Compose)',
      detail: 'ربط عبر QR أو الاكتشاف التلقائي، إعادة اتصال SignalR، وقائمة انتظار Room لمنع فقدان أو تكرار العمليات.',
    },
    {
      icon: GitBranch,
      title: 'خطوط بناء GitHub Actions الآلية',
      detail: 'إنتاج حزمة Windows المستقلة (EXE) وحزمة Android القابلة للتثبيت (APK) تلقائياً عند الرفع إلى GitHub.',
    },
  ];

  return (
    <div dir="rtl" className="min-h-screen bg-[#0B1426] text-[#FAF8F2] flex flex-col justify-between p-6 md:p-12">
      <header className="max-w-5xl w-full mx-auto flex flex-wrap items-center justify-between gap-4 border-b border-[#D4AF37]/25 pb-6">
        <div>
          <p className="text-xs tracking-widest text-[#D4AF37] uppercase font-semibold">MAMO ERP</p>
          <h1 className="text-2xl md:text-3xl font-bold mt-1">إدارة أحمد نوار المامو</h1>
        </div>
        <div className="flex items-center gap-2 border border-[#D4AF37]/40 bg-[#111E36] px-4 py-2 rounded-lg text-sm text-[#E8CFA0]">
          <ShieldCheck className="w-4 h-4 text-[#D4AF37]" />
          <span>حزمة المشروع الكاملة جاهزة للرفع إلى GitHub</span>
        </div>
      </header>

      <main className="max-w-5xl w-full mx-auto my-10 space-y-8">
        <section className="bg-[#111E36] border border-[#D4AF37]/30 rounded-xl p-6 md:p-8">
          <div className="flex items-center gap-3 text-[#D4AF37] mb-3">
            <Wifi className="w-5 h-5" />
            <h2 className="text-lg font-semibold">البنية التنفيذية للمشروع</h2>
          </div>
          <p className="text-[#CBD5E1] leading-relaxed text-sm md:text-base">
            تم إنشاء جميع ملفات مشروع Windows المركزي (.NET 10 WPF) وتطبيق Android المرتبط (Kotlin + Jetpack Compose)
            داخل مجلد <code className="text-[#E8CFA0] font-mono">MAMO_ERP/</code> بالإضافة إلى ملفات{' '}
            <code className="text-[#E8CFA0] font-mono">.github/workflows/</code> لتوليد ملفات{' '}
            <strong className="text-[#FAF8F2]">EXE</strong> و<strong className="text-[#FAF8F2]">APK</strong> تلقائياً عبر GitHub Actions.
          </p>
        </section>

        <section className="grid grid-cols-1 md:grid-cols-2 gap-5">
          {deliverables.map((item) => {
            const Icon = item.icon;
            return (
              <div
                key={item.title}
                className="bg-[#111E36]/80 border border-slate-700/70 rounded-xl p-5 flex items-start gap-4"
              >
                <div className="p-2.5 rounded-lg bg-[#0B1426] border border-[#D4AF37]/30 text-[#D4AF37] shrink-0">
                  <Icon className="w-5 h-5" />
                </div>
                <div>
                  <h3 className="font-semibold text-[#FAF8F2] mb-1">{item.title}</h3>
                  <p className="text-sm text-[#94A3B8] leading-relaxed">{item.detail}</p>
                </div>
              </div>
            );
          })}
        </section>
      </main>

      <footer className="max-w-5xl w-full mx-auto border-t border-slate-800 pt-5 text-xs text-[#94A3B8] flex flex-wrap justify-between gap-2">
        <span>MAMO ERP — نظام محاسبة وإدارة مركزي متعدد الأجهزة</span>
        <span>راجع ملف README_AR.md لخطوات الرفع إلى GitHub وتوليد EXE وAPK</span>
      </footer>
    </div>
  );
}
