import { Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { useApp } from './context/AppContext'
import AppLayout from './layouts/AppLayout'
import LoginPage from './pages/LoginPage'
import RegisterPage from './pages/RegisterPage'
import DashboardPage from './pages/DashboardPage'
import ProductsPage from './pages/ProductsPage'
import CategoriesPage from './pages/CategoriesPage'
import WarehousesPage from './pages/WarehousesPage'
import StockPage from './pages/StockPage'
import SuppliersPage from './pages/SuppliersPage'
import PurchaseRequestsPage from './pages/PurchaseRequestsPage'
import PurchaseOrdersPage from './pages/PurchaseOrdersPage'
import RecommendationsPage from './pages/RecommendationsPage'
import ReportsPage from './pages/ReportsPage'
import { LanguageToggle } from './i18n'
import UsersPage from './pages/UsersPage'
function Protected(){const {user}=useApp();const location=useLocation();return user?<AppLayout/>:<Navigate to="/login" replace state={{from:location}}/>}
<<<<<<< HEAD
function ManagerRoute({children}){const {user}=useApp();return user?.role==='Manager'?children:<Navigate to="/" replace/>}
function RoleRoute({roles,children}){const {user}=useApp();return roles.includes(user?.role)?children:<Navigate to="/" replace/>}
=======
function RoleRoute({roles,children}){const {user}=useApp();return roles.includes(user?.role)?children:<Navigate to="/" replace/>}
function ManagerRoute({children}){return <RoleRoute roles={['Manager']}>{children}</RoleRoute>}
>>>>>>> origin/main
export default function App(){const {user}=useApp();return <>{!user&&<div className="app-lang-float fixed left-4 top-4 z-50"><LanguageToggle/></div>}<Routes><Route path="/login" element={user?<Navigate to="/" replace/>:<LoginPage/>}/><Route path="/register" element={user?<Navigate to="/" replace/>:<RegisterPage/>}/><Route element={<Protected/>}><Route index element={<DashboardPage/>}/><Route path="products" element={<ProductsPage/>}/><Route path="categories" element={<CategoriesPage/>}/><Route path="warehouses" element={<WarehousesPage/>}/><Route path="stock" element={<StockPage/>}/><Route path="suppliers" element={<SuppliersPage/>}/><Route path="purchase-requests" element={<RoleRoute roles={['Manager','PurchasingOfficer']}><PurchaseRequestsPage/></RoleRoute>}/><Route path="purchase-orders" element={<PurchaseOrdersPage/>}/><Route path="recommendations" element={<RecommendationsPage/>}/><Route path="reports" element={<ReportsPage/>}/><Route path="users" element={<ManagerRoute><UsersPage/></ManagerRoute>}/></Route><Route path="*" element={<Navigate to={user?'/':'/login'} replace/>}/></Routes></>}
