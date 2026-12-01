import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError } from '../api/http';
import { adminApi, adminMatchingApi } from '../api/services';
import { analyticsApi } from '../api/phase3';
import ClassManagement from '../components/ClassManagement';
import PostManagement from '../components/PostManagement';
import KycVerificationView from '../components/KycVerificationView';
import SubjectManagementView from '../components/SubjectManagementView';
import UserDetailModal from '../components/UserDetailModal';
import UserManagementView from '../components/UserManagementView';
import type { User } from '../types';
import {
  detailToUser,
  listItemToUser,
  toApiRole,
  toApiStatus,
  toUiCategory,
  toUiClass,
  toUiKycRequest,
  toUiPost,
  toUiSubject,
} from './adapters';

/**
 * Container component: lấy dữ liệu thật từ API (React Query) rồi truyền xuống các view có sẵn.
 * View chỉ lo hiển thị; container lo gọi API — tách biệt trách nhiệm (Container/Presentational).
 */

const showError = (err: unknown) => alert((err as ApiError).message ?? 'Có lỗi xảy ra');

function LoadState({ loading, error }: { loading: boolean; error: unknown }) {
  if (loading) {
    return <div className="p-8 text-center text-slate-400 font-bold text-xs bg-white rounded-3xl border border-slate-100">Đang tải dữ liệu...</div>;
  }
  if (error) {
    return (
      <div className="p-8 text-center text-red-600 font-bold text-xs bg-white rounded-3xl border border-red-100">
        {(error as ApiError).message}
      </div>
    );
  }
  return null;
}

// ------------------------------ Người dùng ------------------------------
export function UsersTab() {
  const queryClient = useQueryClient();
  const [selectedUser, setSelectedUser] = useState<User | null>(null);

  const usersQuery = useQuery({
    queryKey: ['admin', 'users'],
    queryFn: () => adminApi.users({ page: 1, pageSize: 100 }),
  });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['admin', 'users'] });

  const statusMutation = useMutation({
    mutationFn: ({ id, status }: { id: string; status: User['status'] }) => adminApi.changeStatus(Number(id), toApiStatus(status)),
    onSuccess: refresh,
    onError: showError,
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => adminApi.deleteAccount(Number(id)),
    onSuccess: refresh,
    onError: showError,
  });

  const createMutation = useMutation({
    mutationFn: (u: User) => adminApi.createAccount({ fullName: u.name, email: u.email, phone: u.phone, role: toApiRole(u.role) }),
    onSuccess: (created) => {
      alert(`Đã tạo tài khoản ${created.account.email}.\nMật khẩu tạm (chỉ hiện 1 lần): ${created.temporaryPassword}`);
      void refresh();
    },
    onError: showError,
  });

  const openDetail = async (user: User) => {
    setSelectedUser(user); // hiển thị ngay dữ liệu có sẵn, sau đó nạp chi tiết đầy đủ
    try {
      const detail = detailToUser(await adminApi.userDetail(Number(user.id)));
      // Nhật ký hoạt động từ module Analytics (system_logs).
      const activity = await analyticsApi.userActivity(Number(user.id)).catch(() => []);
      detail.details.activityHistory = activity.map((a) => ({
        action: a.description ?? a.action,
        details: `${a.module} · ${a.action}`,
        ipAddress: a.ipAddress ?? '—',
        timestamp: new Date(a.createdAt).toLocaleString('vi-VN'),
      }));
      setSelectedUser(detail);
    } catch (err) {
      showError(err);
    }
  };

  const saveNotes = async (userId: string, notes: string) => {
    try {
      await adminApi.updateNote(Number(userId), notes);
    } catch (err) {
      showError(err);
    }
  };

  const loadState = <LoadState loading={usersQuery.isLoading} error={usersQuery.error} />;
  if (usersQuery.isLoading || usersQuery.error) return loadState;

  return (
    <>
      <UserManagementView
        users={(usersQuery.data?.items ?? []).map(listItemToUser)}
        onSelectUser={(u) => void openDetail(u)}
        onAddUser={(u) => createMutation.mutate(u)}
        onDeleteUser={(id) => deleteMutation.mutate(id)}
        onUpdateStatus={(id, status) => statusMutation.mutate({ id, status })}
      />
      <UserDetailModal
        isOpen={selectedUser !== null}
        onClose={() => setSelectedUser(null)}
        user={selectedUser}
        onSaveNotes={(id, notes) => void saveNotes(id, notes)}
      />
    </>
  );
}

// ------------------------------ Danh mục & môn học ------------------------------
export function SubjectsTab() {
  const queryClient = useQueryClient();
  const categoriesQuery = useQuery({ queryKey: ['admin', 'categories'], queryFn: adminApi.categories });
  const subjectsQuery = useQuery({ queryKey: ['admin', 'subjects'], queryFn: () => adminApi.subjects() });

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin', 'categories'] });
    void queryClient.invalidateQueries({ queryKey: ['admin', 'subjects'] });
  };
  const mutationOptions = { onSuccess: refresh, onError: showError };

  const addCategory = useMutation({
    mutationFn: ({ name, iconName }: { name: string; iconName: string }) => adminApi.createCategory({ name, iconName }),
    ...mutationOptions,
  });
  const deleteCategory = useMutation({ mutationFn: (id: string) => adminApi.deleteCategory(Number(id)), ...mutationOptions });
  const addSubject = useMutation({
    mutationFn: (s: { categoryId: string; name: string; code: string; description: string }) =>
      adminApi.createSubject({ categoryId: Number(s.categoryId), name: s.name, code: s.code, description: s.description }),
    ...mutationOptions,
  });
  const deleteSubject = useMutation({ mutationFn: (id: string) => adminApi.deleteSubject(Number(id)), ...mutationOptions });

  const loading = categoriesQuery.isLoading || subjectsQuery.isLoading;
  const error = categoriesQuery.error ?? subjectsQuery.error;
  if (loading || error) return <LoadState loading={loading} error={error} />;

  return (
    <SubjectManagementView
      categories={(categoriesQuery.data ?? []).map(toUiCategory)}
      subjects={(subjectsQuery.data ?? []).map(toUiSubject)}
      onAddCategory={(c) => addCategory.mutate({ name: c.name, iconName: c.iconName })}
      onAddSubject={(s) => addSubject.mutate({ categoryId: s.categoryId, name: s.name, code: s.code, description: s.description })}
      onDeleteSubject={(id) => deleteSubject.mutate(id)}
      onDeleteCategory={(id) => deleteCategory.mutate(id)}
    />
  );
}

// ------------------------------ KYC ------------------------------
export function KycTab() {
  const queryClient = useQueryClient();
  const kycQuery = useQuery({ queryKey: ['admin', 'kyc'], queryFn: () => adminApi.kycRequests('Pending') });
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin', 'kyc'] });
    void queryClient.invalidateQueries({ queryKey: ['admin', 'users'] });
  };

  const approve = useMutation({
    mutationFn: (id: string) => adminApi.approveKyc(Number(id)),
    onSuccess: () => {
      alert('Đã phê duyệt KYC — gia sư được gắn tích xanh và có thể nhận lớp.');
      refresh();
    },
    onError: showError,
  });
  const reject = useMutation({
    mutationFn: ({ id, reason }: { id: string; reason: string }) => adminApi.rejectKyc(Number(id), reason),
    onSuccess: refresh,
    onError: showError,
  });

  if (kycQuery.isLoading || kycQuery.error) return <LoadState loading={kycQuery.isLoading} error={kycQuery.error} />;

  return (
    <KycVerificationView
      requests={(kycQuery.data ?? []).map(toUiKycRequest)}
      onApprove={(id) => approve.mutate(id)}
      onReject={(id, reason) => reject.mutate({ id, reason })}
    />
  );
}

// ------------------------------ Bài đăng (Phase 2 — module Matching) ------------------------------
export function PostsTab({ searchQuery }: { searchQuery: string }) {
  const queryClient = useQueryClient();
  const postsQuery = useQuery({ queryKey: ['admin', 'posts'], queryFn: () => adminMatchingApi.posts({ pageSize: 100 }) });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['admin', 'posts'] });

  if (postsQuery.isLoading || postsQuery.error) return <LoadState loading={postsQuery.isLoading} error={postsQuery.error} />;

  return (
    <PostManagement
      posts={(postsQuery.data?.items ?? []).map(toUiPost)}
      setPosts={() => undefined}
      searchQuery={searchQuery}
      onApprove={async (id) => {
        await adminMatchingApi.approvePost(Number(id));
        await refresh();
      }}
      onReject={async (id, reason) => {
        await adminMatchingApi.rejectPost(Number(id), reason);
        await refresh();
      }}
    />
  );
}

// ------------------------------ Lớp học (Phase 2 — module Classroom) ------------------------------
export function ClassesConsoleTab({ searchQuery }: { searchQuery: string }) {
  const classesQuery = useQuery({ queryKey: ['admin', 'classes'], queryFn: () => adminMatchingApi.classes({ pageSize: 100 }) });
  if (classesQuery.isLoading || classesQuery.error) return <LoadState loading={classesQuery.isLoading} error={classesQuery.error} />;

  return (
    <ClassManagement
      classes={(classesQuery.data?.items ?? []).map(toUiClass)}
      setClasses={() => undefined}
      searchQuery={searchQuery}
      readOnly
    />
  );
}
