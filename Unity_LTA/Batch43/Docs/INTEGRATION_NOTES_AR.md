# Batch43 integration notes

- Builder ينشئ AurexCharacterWeaponHandlingDriver ويهيئه بعد MotionStateRouter وHandPose وLoadout وAimPosture.
- أضف Profile لكل itemId في Primary Loadout إذا أردت استدعاء SetWeaponFromPrimaryLoadout. يمكن إضافته وقت التشغيل عبر RegisterProfile وإزالته عبر UnregisterProfile، ويحاول Initialize استعادة ملف السلاح المطابق للتجهيز الأساسي المحفوظ. كما يحدّث LoadoutDriver ملف التعامل عند Equip/Unequip في خانة Primary، ويمسح الحالة القديمة عند عدم وجود Profile مطابق.
- يمكن استدعاء SetWeaponProfile(profileId) لتحديد Profile، أو SetWeaponProfile(profile, pivot) لتمرير Pivot يدويًا.
- Sidearm افتراضيًا يستخدم يدًا واحدة ما لم تفعّل usesSupportHand. LongGun وHeavy يطلبان اليد الداعمة تلقائيًا.
- الدعم باليد اليمنى/اليسرى يتحكم به supportHandIndex (0 أو 1)، ويُحتسب مؤشر اليد الأساسية تلقائيًا على أنه اليد الأخرى.
- استخدم SetReadyState للانتقال بين LowReady وHighReady وAiming. ToggleAim يبدّل بين التصويب وHighReady.
- استخدم SetReloading وSetReloadProgress من نظام Reload الفعلي. هذا Driver لا يستهلك ذخيرة ولا ينفذ إعادة التلقيم بنفسه.
- استدعِ ReportShot من حدث إطلاق النار لتمرير الارتداد البصري. لا يغير Spread أو Damage أو Rate of Fire.
- AimStability01 وGripCapability01 وReloadHandlingFactor قيم يقرأها نظام القتال أو UI عند الحاجة.
- يمكن تحديد weaponPivotPath داخل Profile أو تمرير Transform يدويًا. اسم AimPivot هو القيمة الافتراضية.
- Unity Compile وPlay Mode وAPK واختبار جهاز لم تُنفّذ.
