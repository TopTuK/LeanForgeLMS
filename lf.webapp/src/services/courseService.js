import api from '@/services/api';
import { PDF_OBJECT_URL_TTL_MS, fileNameFromDisposition } from '@/services/enrollmentService';

export const fetchCategories = () => api.get('/courses/categories').then((r) => r.data);

export const fetchCourses = ({ page = 1, pageSize = 20 } = {}) =>
  api.get('/courses', { params: { page, pageSize } }).then((r) => r.data);

export const fetchCourse = (id) => api.get(`/courses/${id}`).then((r) => r.data);

export const createCourse = (payload) => api.post('/courses', payload).then((r) => r.data);

export const updateCourse = (courseId, payload) => api.put(`/courses/${courseId}`, payload).then((r) => r.data);

export const uploadCourseCoverImage = (file) => {
  const formData = new FormData();
  formData.append('file', file);
  return api.post('/courses/cover-image', formData).then((r) => r.data);
};

export const importCourse = (file, payload) => {
  const formData = new FormData();
  formData.append('file', file);
  formData.append('title', payload.title);
  formData.append('shortIntroduction', payload.shortIntroduction);
  formData.append('description', payload.description);
  formData.append('categoryId', String(payload.categoryId));
  formData.append('pricingType', payload.pricingType);
  formData.append('enrollmentMode', payload.enrollmentMode);
  formData.append('coverType', payload.coverType);
  if (payload.price != null) formData.append('price', String(payload.price));
  if (payload.coverColor) formData.append('coverColor', payload.coverColor);
  if (payload.coverImageStorageObjectId != null) {
    formData.append('coverImageStorageObjectId', String(payload.coverImageStorageObjectId));
  }
  return api.post('/courses/import', formData).then((r) => r.data);
};

export const fetchCourseCoverImageObjectUrl = (courseId) =>
  api.get(`/courses/${courseId}/cover/image`, { responseType: 'blob' }).then((r) => URL.createObjectURL(r.data));

export const addChapter = (courseId, title) =>
  api.post(`/courses/${courseId}/chapters`, { title }).then((r) => r.data);

export const renameChapter = (courseId, chapterId, title) =>
  api.put(`/courses/${courseId}/chapters/${chapterId}`, { title }).then((r) => r.data);

export const moveChapter = (courseId, chapterId, direction) =>
  api.post(`/courses/${courseId}/chapters/${chapterId}/move`, { direction }).then((r) => r.data);

export const removeChapter = (courseId, chapterId) =>
  api.delete(`/courses/${courseId}/chapters/${chapterId}`).then((r) => r.data);

export const addLesson = (courseId, chapterId, payload) =>
  api.post(`/courses/${courseId}/chapters/${chapterId}/lessons`, payload).then((r) => r.data);

export const updateLesson = (courseId, chapterId, lessonId, payload) =>
  api.put(`/courses/${courseId}/chapters/${chapterId}/lessons/${lessonId}`, payload).then((r) => r.data);

export const moveLesson = (courseId, chapterId, lessonId, direction) =>
  api.post(`/courses/${courseId}/chapters/${chapterId}/lessons/${lessonId}/move`, { direction }).then((r) => r.data);

export const removeLesson = (courseId, chapterId, lessonId) =>
  api.delete(`/courses/${courseId}/chapters/${chapterId}/lessons/${lessonId}`).then((r) => r.data);

export const publishCourse = (courseId) => api.post(`/courses/${courseId}/publish`).then((r) => r.data);

// The author's preview PDF: the whole course, published or not, saved through a blob anchor for the
// same reason as the student download in enrollmentService.
export const downloadCoursePreviewPdf = async (courseId, lang) => {
  const response = await api.get(`/courses/${courseId}/export/pdf`, {
    params: { lang: lang || undefined },
    responseType: 'blob',
  });

  const objectUrl = URL.createObjectURL(response.data);
  try {
    const anchor = document.createElement('a');
    anchor.href = objectUrl;
    anchor.download = fileNameFromDisposition(response.headers['content-disposition'], 'course.pdf');
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
  } finally {
    // click() only queues the download; revoking right away can abort it in some browsers.
    setTimeout(() => URL.revokeObjectURL(objectUrl), PDF_OBJECT_URL_TTL_MS);
  }
};
