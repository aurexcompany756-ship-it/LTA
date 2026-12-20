# Batch42 integration notes

- Builder ينشئ `AurexCharacterLocomotionPolishDriver` و`AurexCharacterAimPostureDriver` ويهيئهما مرة واحدة.
- MotionStateRouter يرسل السرعة وحالة الأرض والركض والانحناء والسباحة إلى طبقة الحركة، ويرسل حالة التصويب والتفاعل إليها.
- `SetTurnInput(-1..1)` يتيح لمتحكم الإدخال تمرير نية الالتفاف قبل أن يتغير اتجاه الشخصية.
- `ReportStopImpulse(0..1)` يمكن استدعاؤه من نظام الحركة لإضافة إحساس توقف أقوى عند فرملة مفاجئة.
- `SetAimInput(Vector2)` و`SetWeaponAimPivot(Transform)` يربطان إدخال التصويب ونقطة ارتداد السلاح.
- `ReportShotRecoil(strength, localDirection)` يستقبل حدث الطلقة من نظام الأسلحة.
- `CurrentAimStabilityFactor` يجمع إصابة الذراع/الرأس مع الحركة والتعب والتوتر؛ يمكن لنظام السلاح تحويله إلى تشتت أو اهتزاز وفق قواعد اللعبة.
- لم يتم تشغيل Unity Compile أو Play Mode أو بناء APK أو اختبار جهاز.
