# LTA Character Batch43 — Weapon Handling & Ready States

Batch43 تضيف طبقة عرض وتحكم لوضع حمل السلاح، مرتبطة بالـLoadout وأنظمة اليدين والتصويب:

- أوضاع تعريف مرنة: Unarmed, Sidearm, Compact, LongGun, Heavy, Tool.
- حالات حمل: Stowed, LowReady, HighReady, Aiming, Reloading.
- ملفات Profiles قابلة للضبط من Inspector أو تسجيلها/إزالتها وقت التشغيل، تربط نوع الحمل بالقبضات وأسلوب اليد الداعمة. يمكن استعادة Profile تلقائيًا إذا طابق معرّف عنصر الـPrimary Loadout المحفوظ.
- وضع يد واحدة أو يدين، مع اختيار مؤشر اليد الداعمة، ودعم تلقائي لقبضتي LongGun وHeavy.
- اكتشاف Weapon Aim Pivot من العنصر المجهز عبر مسار اختياري، أو تمريره مباشرة.
- حدث تبديل حالة السلاح، وحالة إعادة التلقيم ونسبة تقدمها. ويتزامن Profile تلقائيًا مع تغيّر العنصر في خانة Primary Loadout.
- تمرير الارتداد البصري إلى نظام Aim Posture، مع مضاعف Recoil خاص بكل Profile.
- معاملات Aim Stability وGrip وReload Handling تراعي إصابات اللاعب وتعبه عبر MotionStateRouter.
- لا يقرر النظام الضرر أو الذخيرة أو سرعة إعادة التلقيم أو دقة السلاح الفعلية؛ نظام القتال يظل صاحب القرار.

هذا Driver طبقة عرض/تكامل قابلة للربط من Gameplay أو UI. يجب إعداد Profiles لكل عنصر فعلي في Catalog داخل Inspector أو تسجيلها من نظام اللعبة.
