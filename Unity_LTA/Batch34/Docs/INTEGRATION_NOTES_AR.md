# ملاحظات دمج Batch34

- `AurexCharacterEquipmentSocketDriver` يُضاف إلى جذر الشخصية، ويكتشف نقاط اليدين تلقائيًا باستخدام `Rig_Hand_1` و`Rig_Hand_0`. نقاط الظهر والوركين والرأس يمكن ربطها من Inspector أو SetSocket.
- `AttachToSocket` يحمل الغرض، و`Detach` يستعيد الأب والموضع والدوران والمقياس وحالة التفعيل الأصلية.
- `AurexCharacterFootContactDriver` يُضاف إلى نفس GameObject الذي يحمل Animator حتى يصل إليه OnAnimatorIK.
- يجب أن يكون Avatar من نوع Humanoid وأن يكون IK Pass مفعلًا في طبقة Animator، مع Ground Mask مضبوط.
- النظام اختياري، ويتوقف بأمان إذا غاب Animator أو كان Avatar غير صالح/غير Humanoid.
- لم يتم إجراء Unity Compile أو Play Mode أو APK أو اختبار جهاز.
