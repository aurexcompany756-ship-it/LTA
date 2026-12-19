# ملاحظات دمج Batch36

- يضيف `AurexCharacterDetailBuilder.Initialize` المكونات الجديدة ويهيئها بعد تجهيز المعدات والـLoadout.
- `AurexCharacterLoadoutDriver.SetHandPoseDriver` يعيد تطبيق أوضاع الأصابع على العناصر المحفوظة بعد ربط المتحكم.
- `SetCondition(stamina, health, stress, breath, underwater)` يستقبل قيم Gameplay؛ المدير لا يستخرج هذه القيم بنفسه.
- `SetEnvironmentalState` يستقبل سرعة الحركة واتجاه/قوة الرياح والبلل والأتربة والثلج والسباحة، ويرسلها للشعر والملابس والخامات.
- `TriggerHairGrooming(handIndex, strength)` حدث بصري تمهيدي؛ استدعِه من نظام تفاعل اليد/الرأس بعد تحقق مدى الوصول.
- خصائص الخامات اختيارية: `_Wetness` أو `_WetnessAmount`، و`_Dirt` أو `_DirtAmount`، و`_Snow` أو `_SnowAmount`.
- يجب تعيين عظام أطراف الملابس المناسبة من موديل الشخصية النهائي. الاكتشاف بالاسم مجرد fallback.
- تداخل تحريك العظام مع Animator يحتاج مراجعة عملية داخل Unity، خاصة عند وجود Rig أنيميشن مستورد.
- لم يتم تشغيل Unity Compile أو Play Mode أو APK أو اختبار جهاز.
