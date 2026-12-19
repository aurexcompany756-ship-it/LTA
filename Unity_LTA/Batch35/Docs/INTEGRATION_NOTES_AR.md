# ملاحظات دمج Batch35

تم توصيل `AurexCharacterLoadoutDriver` في `AurexCharacterDetailBuilder.Initialize` بعد تهيئة نقاط المعدات والذراع.

إعداد العناصر:
1. تعريف العناصر في `catalog` بمعرفات ثابتة وPrefabs.
2. تحديد موضع/دوران/مقياس كل عنصر في خانته.
3. تفعيل `useTwoHands` للعناصر ثنائية الإمساك وضبط نقطة `Grip_LeftHand` أو إحداثياتها الاحتياطية.
4. استدعاء Equip/Unequip/SwapSlots من واجهة العتاد.
5. الحفظ التلقائي مفعل افتراضيًا مع إمكان Export/Import JSON.

لا تحتوي الحزمة على موديلات المعدات نفسها؛ أضف Prefabs داخل المشروع الكامل ثم اربطها بالـcatalog.
