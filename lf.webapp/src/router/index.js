import { createRouter, createWebHistory } from 'vue-router';
import { useAuthStore } from "@/stores/authStore";
import { storeToRefs } from "pinia";
import { i18n } from '@/i18n';

const HomeView = () => import('@/views/HomeView.vue');
const LoginView = () => import('@/views/LoginView.vue');
const OAuthConsentView = () => import('@/views/OAuthConsentView.vue');
const McpInfoView = () => import('@/views/McpInfoView.vue');
const McpConnectView = () => import('@/views/McpConnectView.vue');
const ContactView = () => import('@/views/ContactView.vue');
const OfferView = () => import('@/views/OfferView.vue');
const CookiePolicyView = () => import('@/views/CookiePolicyView.vue');
const CoursesView = () => import('@/views/CoursesView.vue');
const AvailableCoursesView = () => import('@/views/courses/AvailableCoursesView.vue');
const CourseDetailView = () => import('@/views/courses/CourseDetailView.vue');
const ActiveCoursesView = () => import('@/views/courses/ActiveCoursesView.vue');
const FinishedCoursesView = () => import('@/views/courses/FinishedCoursesView.vue');
const TeachingCoursesView = () => import('@/views/courses/TeachingCoursesView.vue');
const CreateCourseView = () => import('@/views/courses/CreateCourseView.vue');
const CourseEditorView = () => import('@/views/courses/CourseEditorView.vue');
const CourseScormView = () => import('@/views/courses/CourseScormView.vue');
const CourseSettingsView = () => import('@/views/courses/CourseSettingsView.vue');
const LessonEditorView = () => import('@/views/courses/LessonEditorView.vue');
const CourseLearnView = () => import('@/views/courses/CourseLearnView.vue');
const PaymentResultView = () => import('@/views/payments/PaymentResultView.vue');
const EventsView = () => import('@/views/EventsView.vue');
const CertificatesView = () => import('@/views/CertificatesView.vue');
const ProfileView = () => import('@/views/ProfileView.vue');
const AdminLayout = () => import('@/layout/AdminLayout.vue');
const AdminUsersView = () => import('@/views/admin/AdminUsersView.vue');
const AdminCoursesView = () => import('@/views/admin/AdminCoursesView.vue');
const AdminCategoriesView = () => import('@/views/admin/AdminCategoriesView.vue');
const AdminPromoCodesView = () => import('@/views/admin/AdminPromoCodesView.vue');
const AdminPaymentsView = () => import('@/views/admin/AdminPaymentsView.vue');
const AdminNewsView = () => import('@/views/admin/AdminNewsView.vue');
const AdminNewsEditorView = () => import('@/views/admin/AdminNewsEditorView.vue');
const AdminQuestionsView = () => import('@/views/admin/AdminQuestionsView.vue');
const NewsListView = () => import('@/views/news/NewsListView.vue');
const NewsDetailView = () => import('@/views/news/NewsDetailView.vue');
const NotificationsView = () => import('@/views/NotificationsView.vue');
const QuestionsView = () => import('@/views/QuestionsView.vue');
const MyGroupsView = () => import('@/views/groups/MyGroupsView.vue');
const GroupChatView = () => import('@/views/groups/GroupChatView.vue');
const ScheduleView = () => import('@/views/ScheduleView.vue');
const TeachingGroupsView = () => import('@/views/teaching/TeachingGroupsView.vue');
const TeachingLecturesView = () => import('@/views/teaching/TeachingLecturesView.vue');

const routes = [
    {
        path: '/',
        name: 'Home',
        component: HomeView,
        meta: {
            title: 'home_view_title',
            requiresAuth: false,
        }
    },
    {
        path: '/login',
        name: 'Login',
        component: LoginView,
        meta: {
            title: 'login_view_title',
            requiresAuth: false,
        }
    },
    {
        // Reached from /connect/authorize, which already checked the session and author role.
        path: '/oauth/consent',
        name: 'OAuthConsent',
        component: OAuthConsentView,
        meta: {
            title: 'oauth_consent_view_title',
            requiresAuth: true,
            roles: ['Instructor', 'CourseCreator', 'Admin'],
        }
    },
    {
        path: '/mcp',
        name: 'McpInfo',
        component: McpInfoView,
        meta: {
            title: 'mcp_info_view_title',
            requiresAuth: false,
            public: true,
        }
    },
    {
        path: '/mcp/connect',
        name: 'McpConnect',
        component: McpConnectView,
        meta: {
            title: 'mcp_connect_view_title',
            requiresAuth: true,
            roles: ['Instructor', 'CourseCreator', 'Admin'],
        }
    },
    {
        path: '/contact',
        name: 'Contact',
        component: ContactView,
        meta: {
            title: 'contact_view_title',
            requiresAuth: false,
            public: true,
        }
    },
    {
        path: '/offer',
        name: 'Offer',
        component: OfferView,
        meta: {
            title: 'offer_view_title',
            requiresAuth: false,
            public: true,
        }
    },
    {
        path: '/cookies',
        name: 'Cookies',
        component: CookiePolicyView,
        meta: {
            title: 'cookies_view_title',
            requiresAuth: false,
            public: true,
        }
    },
    // `public: true` keeps signed-in users from being bounced to Courses: public news is
    // readable by everyone, rendered in whichever layout matches the session.
    {
        path: '/news',
        name: 'NewsList',
        component: NewsListView,
        meta: {
            title: 'news_view_title',
            requiresAuth: false,
            public: true,
        }
    },
    {
        path: '/news/:id(\\d+)',
        name: 'NewsDetail',
        component: NewsDetailView,
        meta: {
            title: 'news_view_title',
            requiresAuth: false,
            public: true,
        }
    },
    {
        path: '/notifications',
        name: 'Notifications',
        component: NotificationsView,
        meta: {
            title: 'notifications_view_title',
            requiresAuth: true,
        }
    },
    {
        // The optional id deep-links (and back/forward-navigates) straight to one conversation.
        path: '/questions/:id(\\d+)?',
        name: 'Questions',
        component: QuestionsView,
        meta: {
            title: 'questions_view_title',
            requiresAuth: true,
        }
    },
    {
        path: '/groups',
        name: 'Groups',
        component: MyGroupsView,
        meta: {
            title: 'groups_view_title',
            requiresAuth: true,
        }
    },
    {
        // Access (member with an active enrollment, or teaching staff) is enforced by the API.
        path: '/groups/:groupId(\\d+)/chat',
        name: 'GroupChat',
        component: GroupChatView,
        meta: {
            title: 'group_chat_view_title',
            requiresAuth: true,
        }
    },
    {
        path: '/schedule',
        name: 'Schedule',
        component: ScheduleView,
        meta: {
            title: 'schedule_view_title',
            requiresAuth: true,
        }
    },
    // Instructor is allowed here (unlike the content editor): assigned instructors run groups and
    // lectures for courses they don't own. Per-course access is checked by the API.
    {
        path: '/teaching/:courseId(\\d+)/groups',
        name: 'TeachingGroups',
        component: TeachingGroupsView,
        meta: {
            title: 'teaching_groups_view_title',
            requiresAuth: true,
            roles: ['Instructor', 'CourseCreator', 'Admin'],
        }
    },
    {
        path: '/teaching/:courseId(\\d+)/lectures',
        name: 'TeachingLectures',
        component: TeachingLecturesView,
        meta: {
            title: 'teaching_lectures_view_title',
            requiresAuth: true,
            roles: ['Instructor', 'CourseCreator', 'Admin'],
        }
    },
    {
        path: '/courses',
        component: CoursesView,
        meta: {
            requiresAuth: true,
        },
        children: [
            { path: '', name: 'Courses', redirect: { name: 'CoursesAvailable' } },
            {
                path: 'available',
                name: 'CoursesAvailable',
                component: AvailableCoursesView,
                meta: {
                    title: 'courses_available_view_title',
                    requiresAuth: true,
                }
            },
            {
                path: 'preview/:id',
                name: 'CourseDetail',
                component: CourseDetailView,
                meta: {
                    title: 'courses_detail_view_title',
                    requiresAuth: true,
                }
            },
            {
                path: 'active',
                name: 'CoursesActive',
                component: ActiveCoursesView,
                meta: {
                    title: 'courses_active_view_title',
                    requiresAuth: true,
                }
            },
            {
                path: 'finished',
                name: 'CoursesFinished',
                component: FinishedCoursesView,
                meta: {
                    title: 'courses_finished_view_title',
                    requiresAuth: true,
                }
            },
            {
                path: 'teaching',
                name: 'CoursesTeaching',
                component: TeachingCoursesView,
                meta: {
                    title: 'courses_teaching_view_title',
                    requiresAuth: true,
                    roles: ['Instructor', 'CourseCreator', 'Admin'],
                }
            },
            {
                path: 'create',
                name: 'CoursesCreate',
                component: CreateCourseView,
                meta: {
                    title: 'courses_create_view_title',
                    requiresAuth: true,
                    roles: ['CourseCreator', 'Admin'],
                }
            },
            {
                path: 'edit/:id',
                name: 'CourseEdit',
                component: CourseEditorView,
                meta: {
                    title: 'courses_edit_view_title',
                    requiresAuth: true,
                    roles: ['CourseCreator', 'Admin'],
                }
            },
            {
                path: 'edit/:id/scorm',
                name: 'CourseScorm',
                component: CourseScormView,
                meta: {
                    title: 'courses_edit_view_title',
                    requiresAuth: true,
                    roles: ['CourseCreator', 'Admin'],
                }
            },
            {
                path: 'edit/:id/settings',
                name: 'CourseSettings',
                component: CourseSettingsView,
                meta: {
                    title: 'courses_settings_view_title',
                    requiresAuth: true,
                    roles: ['CourseCreator', 'Admin'],
                }
            },
            {
                path: 'edit/:courseId/chapters/:chapterId/lessons/:lessonId',
                name: 'LessonEdit',
                component: LessonEditorView,
                meta: {
                    title: 'courses_lesson_edit_view_title',
                    requiresAuth: true,
                    roles: ['CourseCreator', 'Admin'],
                }
            },
            {
                path: 'learn/:enrollmentId',
                name: 'CourseLearn',
                component: CourseLearnView,
                meta: {
                    title: 'courses_learn_view_title',
                    requiresAuth: true,
                }
            },
        ],
    },
    {
        path: '/payments/success',
        name: 'PaymentSuccess',
        component: PaymentResultView,
        props: { outcome: 'success' },
        meta: {
            title: 'payment_result_view_title',
            requiresAuth: true,
        }
    },
    {
        path: '/payments/fail',
        name: 'PaymentFail',
        component: PaymentResultView,
        props: { outcome: 'fail' },
        meta: {
            title: 'payment_result_view_title',
            requiresAuth: true,
        }
    },
    {
        path: '/events',
        name: 'Events',
        component: EventsView,
        meta: {
            title: 'events_view_title',
            requiresAuth: true,
        }
    },
    {
        path: '/certificates',
        name: 'Certificates',
        component: CertificatesView,
        meta: {
            title: 'certificates_view_title',
            requiresAuth: true,
        }
    },
    {
        path: '/profile',
        name: 'Profile',
        component: ProfileView,
        meta: {
            title: 'profile_view_title',
            requiresAuth: true,
        }
    },
    {
        path: '/admin',
        component: AdminLayout,
        meta: {
            requiresAuth: true,
            roles: ['Admin'],
        },
        children: [
            { path: '', redirect: { name: 'AdminUsers' } },
            {
                path: 'users',
                name: 'AdminUsers',
                component: AdminUsersView,
                meta: {
                    title: 'admin_users_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'courses',
                name: 'AdminCourses',
                component: AdminCoursesView,
                meta: {
                    title: 'admin_courses_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'categories',
                name: 'AdminCategories',
                component: AdminCategoriesView,
                meta: {
                    title: 'admin_categories_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'promo-codes',
                name: 'AdminPromoCodes',
                component: AdminPromoCodesView,
                meta: {
                    title: 'admin_promo_codes_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'payments',
                name: 'AdminPayments',
                component: AdminPaymentsView,
                meta: {
                    title: 'admin_payments_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'news',
                name: 'AdminNews',
                component: AdminNewsView,
                meta: {
                    title: 'admin_news_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'news/new',
                name: 'AdminNewsCreate',
                component: AdminNewsEditorView,
                meta: {
                    title: 'admin_news_editor_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'news/:id(\\d+)/edit',
                name: 'AdminNewsEdit',
                component: AdminNewsEditorView,
                meta: {
                    title: 'admin_news_editor_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
            {
                path: 'questions',
                name: 'AdminQuestions',
                component: AdminQuestionsView,
                meta: {
                    title: 'admin_questions_view_title',
                    requiresAuth: true,
                    roles: ['Admin'],
                }
            },
        ],
    },
];

const router = createRouter({
    //history: createWebHashHistory(),
    history: createWebHistory(),
    routes,
    scrollBehavior(to, from, savedPosition) {
        return savedPosition || { top: 0 };
    },
});

router.beforeEach(async (to, from) => {
    console.log(`Router::beforeEach: from: ${from.name} -> to: ${to.name}`);

    const authStore = useAuthStore()
    // The session lives in an HttpOnly cookie, so auth state comes from a one-time API probe.
    await authStore.ensureInitialized()

    const { isAuthenticated } = storeToRefs(authStore)
    console.log('Router::beforeEach: isAuthenticated=', isAuthenticated.value)

    if (isAuthenticated.value) {
        if (!to.meta.requiresAuth && !to.meta.public) {
            console.log('Router::beforeEach: route does not require auth. Redirecting to Courses')
            return { name: 'Courses' }
        }

        if (to.meta.roles?.length) {
            if (!authStore.user) await authStore.fetchUser()

            if (!authStore.user || !to.meta.roles.includes(authStore.user.role)) {
                // The public MCP page explains the feature to anyone who is not a course author.
                const fallback = to.name === 'McpConnect' ? 'McpInfo' : 'Courses'
                console.log('Router::beforeEach: route requires role(s):', to.meta.roles, '. Redirecting to', fallback)
                return { name: fallback }
            }
        }
    }
    else {
        // Allow access to routes that don't require auth
        if (to.meta.requiresAuth) {
            console.log('Router::beforeEach: route requires auth. Block navigation')
            // Login only carries an OAuth flow forward through returnUrl, and only to the authorize endpoint.
            if (to.name === 'OAuthConsent') {
                const queryStart = to.fullPath.indexOf('?')
                const query = queryStart >= 0 ? to.fullPath.slice(queryStart) : ''
                return { name: 'Login', query: { returnUrl: `/connect/authorize${query}` } }
            }
            return {
                name: 'Login',
                query: { redirectTo: encodeURIComponent(to.fullPath) }
            }
        }
    }
});

router.afterEach((to) => {
    if (to.meta.title) {
        document.title = i18n.global.t(to.meta.title);
    }
});

export default router;