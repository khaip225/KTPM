import React, { useEffect, useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  BadgeCheck,
  Camera,
  FileText,
  GraduationCap,
  LoaderCircle,
  LogOut,
  MapPin,
  ShieldAlert,
  ShieldCheck,
  Trash2,
  Upload,
  User,
} from 'lucide-react';
import type { ApiError } from '../../api/http';
import { catalogApi, meApi } from '../../api/services';
import type { Gender, KycDocumentDto, KycDocumentType, MyProfile, TeachingMode } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { avatarOf, formatDateTime } from '../../lib/format';

const DOC_TYPES: { type: KycDocumentType; label: string; hint: string }[] = [
  { type: 'IdCard', label: 'CCCD / CMND', hint: 'Ảnh mặt trước, rõ số và họ tên' },
  { type: 'StudentCard', label: 'Thẻ sinh viên', hint: 'Nếu bạn đang là sinh viên' },
  { type: 'Degree', label: 'Bằng cấp', hint: 'Bằng tốt nghiệp cao nhất' },
  { type: 'Certificate', label: 'Chứng chỉ', hint: 'IELTS, TOEIC, chứng chỉ sư phạm...' },
];

const inputClass =
  'w-full px-3 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none transition';

function Section({ icon: Icon, title, children }: { icon: React.ElementType; title: string; children: React.ReactNode }) {
  return (
    <section className="bg-white rounded-2xl p-6 border border-gray-100 shadow-sm space-y-5">
      <div className="flex items-center gap-3 border-b border-gray-50 pb-3">
        <Icon className="w-5 h-5 text-[#0037b0]" />
        <h3 className="font-display font-bold text-sm text-gray-900">{title}</h3>
      </div>
      {children}
    </section>
  );
}

function Label({ text, children }: { text: string; children: React.ReactNode }) {
  return (
    <label className="block space-y-1">
      <span className="block text-xs font-semibold text-gray-500 px-1">{text}</span>
      {children}
    </label>
  );
}

function useSaveState() {
  const [state, setState] = useState<{ saving: boolean; message?: string; error?: string }>({ saving: false });
  const run = async (action: () => Promise<void>, success: string) => {
    setState({ saving: true });
    try {
      await action();
      setState({ saving: false, message: success });
    } catch (err) {
      setState({ saving: false, error: (err as ApiError).message });
    }
  };
  return { ...state, run };
}

function SaveBar({ saving, message, error, onSave, label }: {
  saving: boolean; message?: string; error?: string; onSave: () => void; label: string;
}) {
  return (
    <div className="flex flex-col sm:flex-row sm:items-center justify-end gap-3 pt-2">
      {error && <p className="text-xs font-semibold text-red-600 sm:mr-auto">{error}</p>}
      {message && !error && <p className="text-xs font-semibold text-emerald-700 sm:mr-auto">{message}</p>}
      <button
        type="button"
        onClick={onSave}
        disabled={saving}
        className="px-5 py-2.5 bg-[#0037b0] hover:bg-blue-800 text-white text-xs font-bold rounded-xl shadow disabled:opacity-60 inline-flex items-center justify-center gap-2"
      >
        {saving && <LoaderCircle className="w-4 h-4 animate-spin" />}
        {label}
      </button>
    </div>
  );
}

/** FR-PROFILE-01/02 + FR-KYC-01: hồ sơ cá nhân, hồ sơ giảng dạy và xác thực danh tính của gia sư. */
export default function TutorProfilePage() {
  const { profile, setProfile, logout } = useAuth();
  if (!profile?.tutor) return null;
  return <TutorProfileForm profile={profile} onProfile={setProfile} onLogout={logout} />;
}

function TutorProfileForm({ profile, onProfile, onLogout }: {
  profile: MyProfile; onProfile: (p: MyProfile) => void; onLogout: () => Promise<void>;
}) {
  const tutor = profile.tutor!;
  const subjectsQuery = useQuery({ queryKey: ['catalog', 'subjects'], queryFn: () => catalogApi.subjects() });

  // ----- Thông tin cá nhân -----
  const [personal, setPersonal] = useState({
    fullName: profile.fullName,
    gender: profile.gender ?? '',
    birthDate: profile.birthDate ?? '',
    address: profile.address ?? '',
    latitude: profile.latitude?.toString() ?? '',
    longitude: profile.longitude?.toString() ?? '',
    bio: profile.bio ?? '',
  });
  const personalSave = useSaveState();

  // ----- Hồ sơ giảng dạy -----
  const [teaching, setTeaching] = useState({
    experienceYears: tutor.experienceYears.toString(),
    teachingFee: tutor.teachingFee.toString(),
    educationLevel: tutor.educationLevel ?? '',
    university: tutor.university ?? '',
    major: tutor.major ?? '',
    teachingMode: tutor.teachingMode,
  });
  const [subjectIds, setSubjectIds] = useState<number[]>(tutor.subjects.map((s) => s.id));
  const teachingSave = useSaveState();

  const avatarInput = useRef<HTMLInputElement>(null);
  const [avatarError, setAvatarError] = useState<string>();
  const [kycBusy, setKycBusy] = useState<KycDocumentType | null>(null);
  const [kycError, setKycError] = useState<string>();

  useEffect(() => {
    setSubjectIds(tutor.subjects.map((s) => s.id));
  }, [tutor.subjects]);

  const savePersonal = () =>
    personalSave.run(async () => {
      onProfile(
        await meApi.updateProfile({
          fullName: personal.fullName,
          gender: (personal.gender || null) as Gender | null,
          birthDate: personal.birthDate || null,
          address: personal.address || null,
          latitude: personal.latitude ? Number(personal.latitude) : null,
          longitude: personal.longitude ? Number(personal.longitude) : null,
          bio: personal.bio || null,
        }),
      );
    }, 'Đã lưu thông tin cá nhân.');

  const saveTeaching = () =>
    teachingSave.run(async () => {
      onProfile(
        await meApi.updateTutorProfile({
          experienceYears: Number(teaching.experienceYears || 0),
          teachingFee: Number(teaching.teachingFee || 0),
          educationLevel: teaching.educationLevel || null,
          university: teaching.university || null,
          major: teaching.major || null,
          teachingMode: teaching.teachingMode as TeachingMode,
          subjectIds,
        }),
      );
    }, 'Đã lưu hồ sơ giảng dạy.');

  const fillCurrentLocation = () => {
    if (!navigator.geolocation) return;
    navigator.geolocation.getCurrentPosition((pos) =>
      setPersonal((p) => ({ ...p, latitude: pos.coords.latitude.toFixed(6), longitude: pos.coords.longitude.toFixed(6) })),
    );
  };

  const uploadAvatar = async (file?: File) => {
    if (!file) return;
    setAvatarError(undefined);
    try {
      onProfile(await meApi.uploadAvatar(file));
    } catch (err) {
      setAvatarError((err as ApiError).message);
    }
  };

  const reloadProfile = async () => onProfile(await meApi.get());

  const uploadKyc = async (type: KycDocumentType, file?: File) => {
    if (!file) return;
    setKycError(undefined);
    setKycBusy(type);
    try {
      await meApi.uploadKycDocument(type, file);
      await reloadProfile();
    } catch (err) {
      setKycError((err as ApiError).message);
    } finally {
      setKycBusy(null);
    }
  };

  const deleteKyc = async (doc: KycDocumentDto) => {
    if (!confirm('Xoá tài liệu này?')) return;
    try {
      await meApi.deleteKycDocument(doc.id);
      await reloadProfile();
    } catch (err) {
      setKycError((err as ApiError).message);
    }
  };

  const latestDoc = (type: KycDocumentType) => tutor.kycDocuments.find((d) => d.documentType === type);

  return (
    <div className="space-y-6">
      {/* Thẻ tổng quan */}
      <section className="bg-white rounded-2xl p-6 border border-gray-100 shadow-sm flex flex-col sm:flex-row items-center gap-5">
        <button
          type="button"
          onClick={() => avatarInput.current?.click()}
          className="relative w-24 h-24 rounded-full overflow-hidden border-4 border-blue-50 shadow-md group shrink-0"
          aria-label="Đổi ảnh đại diện"
        >
          <img src={avatarOf(profile.fullName, profile.avatarUrl)} alt={profile.fullName} className="w-full h-full object-cover" />
          <span className="absolute inset-0 bg-black/40 opacity-0 group-hover:opacity-100 transition flex items-center justify-center">
            <Camera className="w-6 h-6 text-white" />
          </span>
        </button>
        <input
          ref={avatarInput}
          type="file"
          accept="image/png,image/jpeg,image/webp"
          className="hidden"
          onChange={(e) => void uploadAvatar(e.target.files?.[0])}
        />
        <div className="text-center sm:text-left">
          <h2 className="font-display text-lg font-bold text-gray-900 flex items-center gap-1.5 justify-center sm:justify-start">
            {profile.fullName}
            {tutor.trustedBadge && <BadgeCheck className="w-5 h-5 text-[#0037b0]" aria-label="Gia sư đã xác thực" />}
          </h2>
          <p className="text-xs text-gray-500 mt-1">
            {profile.email} · {profile.phone}
          </p>
          <div className="flex flex-wrap gap-2 mt-3 justify-center sm:justify-start">
            <KycBadge status={tutor.kycStatus} />
            <span className="inline-flex items-center px-3 py-1 rounded-full text-xs font-semibold bg-orange-50 text-orange-800">
              ⭐ {tutor.ratingAvg.toFixed(1)} ({tutor.totalReviews} đánh giá)
            </span>
          </div>
          {avatarError && <p className="text-xs font-semibold text-red-600 mt-2">{avatarError}</p>}
        </div>
      </section>

      {/* KYC */}
      <Section icon={ShieldCheck} title="Xác thực danh tính (KYC)">
        {tutor.kycStatus === 'Approved' ? (
          <p className="text-sm text-emerald-800 bg-emerald-50 border border-emerald-100 rounded-xl p-3">
            Hồ sơ đã được duyệt — bạn đã có tích xanh và có thể nhận lớp.
          </p>
        ) : (
          <p className="text-sm text-gray-600 bg-blue-50/60 border border-blue-100 rounded-xl p-3">
            Theo quy định, gia sư phải hoàn tất KYC mới được gửi yêu cầu nhận lớp. Tải lên ít nhất CCCD và một giấy tờ
            chứng minh trình độ; admin sẽ duyệt trong 24 giờ.
          </p>
        )}
        {tutor.kycStatus === 'Rejected' && tutor.kycRejectReason && (
          <p className="text-sm text-red-700 bg-red-50 border border-red-100 rounded-xl p-3 flex gap-2">
            <ShieldAlert className="w-4 h-4 shrink-0 mt-0.5" /> Bị từ chối: {tutor.kycRejectReason}. Vui lòng tải lại giấy tờ.
          </p>
        )}
        {kycError && <p className="text-xs font-semibold text-red-600">{kycError}</p>}

        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
          {DOC_TYPES.map(({ type, label, hint }) => {
            const doc = latestDoc(type);
            const isImage = doc && !doc.fileUrl.toLowerCase().endsWith('.pdf');
            return (
              <div key={type} className="border border-gray-100 rounded-xl p-3.5 flex gap-3 items-start">
                <div className="w-16 h-16 rounded-lg bg-gray-50 border border-gray-100 overflow-hidden flex items-center justify-center shrink-0">
                  {doc ? (
                    isImage ? (
                      <img src={doc.fileUrl} alt={label} className="w-full h-full object-cover" />
                    ) : (
                      <FileText className="w-6 h-6 text-gray-400" />
                    )
                  ) : (
                    <Upload className="w-5 h-5 text-gray-300" />
                  )}
                </div>
                <div className="flex-1 min-w-0 space-y-1">
                  <p className="text-sm font-bold text-gray-800">{label}</p>
                  {doc ? (
                    <p className="text-[11px] text-gray-500 truncate">
                      <a href={doc.fileUrl} target="_blank" rel="noreferrer" className="underline">
                        {doc.fileName}
                      </a>{' '}
                      · <DocStatus status={doc.status} />
                    </p>
                  ) : (
                    <p className="text-[11px] text-gray-400">{hint}</p>
                  )}
                  {tutor.kycStatus !== 'Approved' && (
                    <div className="flex gap-2 pt-1">
                      <label className="text-[11px] font-bold text-[#0037b0] cursor-pointer hover:underline">
                        {kycBusy === type ? 'Đang tải lên...' : doc ? 'Tải lại' : 'Tải lên'}
                        <input
                          type="file"
                          accept="image/png,image/jpeg,image/webp,application/pdf"
                          className="hidden"
                          disabled={kycBusy !== null}
                          onChange={(e) => void uploadKyc(type, e.target.files?.[0])}
                        />
                      </label>
                      {doc?.status === 'Pending' && (
                        <button type="button" onClick={() => void deleteKyc(doc)} className="text-[11px] text-red-500 inline-flex items-center gap-1">
                          <Trash2 className="w-3 h-3" /> Xoá
                        </button>
                      )}
                    </div>
                  )}
                </div>
              </div>
            );
          })}
        </div>
        {tutor.kycDocuments.length > 0 && (
          <p className="text-[11px] text-gray-400">Lần tải gần nhất: {formatDateTime(tutor.kycDocuments[0].createdAt)}</p>
        )}
      </Section>

      {/* Hồ sơ giảng dạy */}
      <Section icon={GraduationCap} title="Hồ sơ giảng dạy">
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <Label text="Số năm kinh nghiệm">
            <input className={inputClass} type="number" min={0} max={60} value={teaching.experienceYears}
              onChange={(e) => setTeaching({ ...teaching, experienceYears: e.target.value })} />
          </Label>
          <Label text="Học phí đề xuất (VNĐ / buổi)">
            <input className={inputClass} type="number" min={0} step={10000} value={teaching.teachingFee}
              onChange={(e) => setTeaching({ ...teaching, teachingFee: e.target.value })} />
          </Label>
          <Label text="Trình độ học vấn">
            <input className={inputClass} value={teaching.educationLevel} placeholder="Cử nhân, Thạc sĩ, Sinh viên năm 3..."
              onChange={(e) => setTeaching({ ...teaching, educationLevel: e.target.value })} />
          </Label>
          <Label text="Trường">
            <input className={inputClass} value={teaching.university} placeholder="ĐH Sư phạm Đà Nẵng"
              onChange={(e) => setTeaching({ ...teaching, university: e.target.value })} />
          </Label>
          <Label text="Chuyên ngành">
            <input className={inputClass} value={teaching.major}
              onChange={(e) => setTeaching({ ...teaching, major: e.target.value })} />
          </Label>
          <Label text="Hình thức dạy">
            <select className={inputClass} value={teaching.teachingMode}
              onChange={(e) => setTeaching({ ...teaching, teachingMode: e.target.value as TeachingMode })}>
              <option value="Both">Cả tại nhà và online</option>
              <option value="Offline">Tại nhà</option>
              <option value="Online">Online</option>
            </select>
          </Label>
        </div>

        <div className="space-y-2">
          <span className="block text-xs font-semibold text-gray-500 px-1">Môn dạy (tối đa 10)</span>
          {subjectsQuery.isLoading && <p className="text-xs text-gray-400">Đang tải danh sách môn...</p>}
          {subjectsQuery.isError && <p className="text-xs text-red-600">Không tải được danh sách môn học.</p>}
          <div className="flex flex-wrap gap-2">
            {subjectsQuery.data?.map((s) => {
              const active = subjectIds.includes(s.id);
              return (
                <button
                  key={s.id}
                  type="button"
                  aria-pressed={active}
                  onClick={() => setSubjectIds((ids) => (active ? ids.filter((id) => id !== s.id) : [...ids, s.id]))}
                  className={`px-3 py-1.5 rounded-full text-xs font-semibold border transition ${
                    active ? 'bg-[#0037b0] text-white border-[#0037b0]' : 'bg-white text-gray-600 border-gray-200 hover:border-[#0037b0]'
                  }`}
                >
                  {s.name}
                </button>
              );
            })}
          </div>
        </div>

        <SaveBar {...teachingSave} onSave={() => void saveTeaching()} label="Lưu hồ sơ giảng dạy" />
      </Section>

      {/* Thông tin cá nhân */}
      <Section icon={User} title="Thông tin cá nhân">
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <Label text="Họ và tên">
            <input className={inputClass} value={personal.fullName} onChange={(e) => setPersonal({ ...personal, fullName: e.target.value })} />
          </Label>
          <Label text="Giới tính">
            <select className={inputClass} value={personal.gender} onChange={(e) => setPersonal({ ...personal, gender: e.target.value })}>
              <option value="">Không muốn nêu</option>
              <option value="Male">Nam</option>
              <option value="Female">Nữ</option>
              <option value="Other">Khác</option>
            </select>
          </Label>
          <Label text="Ngày sinh">
            <input className={inputClass} type="date" value={personal.birthDate} onChange={(e) => setPersonal({ ...personal, birthDate: e.target.value })} />
          </Label>
          <Label text="Địa chỉ dạy">
            <input className={inputClass} value={personal.address} placeholder="Quận Hải Châu, Đà Nẵng"
              onChange={(e) => setPersonal({ ...personal, address: e.target.value })} />
          </Label>
          <Label text="Vĩ độ (GPS)">
            <input className={inputClass} value={personal.latitude} onChange={(e) => setPersonal({ ...personal, latitude: e.target.value })} />
          </Label>
          <Label text="Kinh độ (GPS)">
            <input className={inputClass} value={personal.longitude} onChange={(e) => setPersonal({ ...personal, longitude: e.target.value })} />
          </Label>
        </div>
        <button type="button" onClick={fillCurrentLocation} className="text-xs font-bold text-[#0037b0] inline-flex items-center gap-1">
          <MapPin className="w-3.5 h-3.5" /> Lấy vị trí hiện tại
        </button>
        <Label text="Giới thiệu bản thân">
          <textarea className={`${inputClass} min-h-[96px]`} value={personal.bio} maxLength={2000}
            onChange={(e) => setPersonal({ ...personal, bio: e.target.value })} />
        </Label>
        <SaveBar {...personalSave} onSave={() => void savePersonal()} label="Lưu thông tin" />
      </Section>

      <button
        onClick={() => void onLogout()}
        className="w-full bg-red-50 hover:bg-red-100 text-red-700 py-3.5 rounded-xl border border-red-100 font-bold text-sm flex items-center justify-center gap-2"
      >
        <LogOut className="w-4 h-4" /> Đăng xuất
      </button>
    </div>
  );
}

function KycBadge({ status }: { status: string }) {
  const map: Record<string, { text: string; cls: string }> = {
    None: { text: 'Chưa xác thực KYC', cls: 'bg-gray-100 text-gray-600' },
    Pending: { text: 'KYC đang chờ duyệt', cls: 'bg-amber-50 text-amber-800' },
    Approved: { text: 'Đã xác thực', cls: 'bg-emerald-50 text-emerald-800' },
    Rejected: { text: 'KYC bị từ chối', cls: 'bg-red-50 text-red-700' },
  };
  const { text, cls } = map[status] ?? map.None;
  return <span className={`inline-flex items-center px-3 py-1 rounded-full text-xs font-semibold ${cls}`}>{text}</span>;
}

function DocStatus({ status }: { status: string }) {
  const text = status === 'Approved' ? 'Đã duyệt' : status === 'Rejected' ? 'Từ chối' : 'Chờ duyệt';
  const cls = status === 'Approved' ? 'text-emerald-700' : status === 'Rejected' ? 'text-red-600' : 'text-amber-700';
  return <span className={`font-semibold ${cls}`}>{text}</span>;
}
