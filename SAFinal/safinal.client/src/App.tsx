import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import AuthProvider from './auth/AuthProvider';
import RequireAuth from './auth/RequireAuth';
import HomePage from './home/HomePage';
import AppShell from './layout/AppShell';
import CommonPage from './pages/CommonPage';
import EnrollmentsPage from './pages/EnrollmentsPage';
import LoginPage from './pages/LoginPage';
import NotFoundPage from './pages/NotFoundPage';
import ProfilePage from './pages/ProfilePage';
import ProgressPage from './pages/ProgressPage';
import RegisterPage from './pages/RegisterPage';
import SettingsPage from './pages/SettingsPage';
import VerifyPage from './pages/VerifyPage';
import TimetablePage from './timetable/TimetablePage';
import ToastProvider from './ui/ToastProvider';
import './ui/ui.css';

export default function App() {
    return (
        <BrowserRouter>
            <AuthProvider>
                <ToastProvider>
                    <Routes>
                        <Route element={<AppShell />}>
                            <Route index element={<HomePage />} />
                            <Route path="planner" element={<TimetablePage />} />
                            <Route path="login" element={<LoginPage />} />
                            <Route path="register" element={<RegisterPage />} />
                            <Route path="verify" element={<VerifyPage />} />
                            <Route element={<RequireAuth />}>
                                <Route path="progress" element={<ProgressPage />} />
                                <Route path="enrollments" element={<EnrollmentsPage />} />
                                <Route path="common" element={<CommonPage />} />
                                <Route path="thresholds" element={<Navigate to="/common" replace />} />
                                <Route path="profile" element={<ProfilePage />} />
                                <Route path="settings" element={<SettingsPage />} />
                            </Route>
                            <Route path="*" element={<NotFoundPage />} />
                        </Route>
                    </Routes>
                </ToastProvider>
            </AuthProvider>
        </BrowserRouter>
    );
}
