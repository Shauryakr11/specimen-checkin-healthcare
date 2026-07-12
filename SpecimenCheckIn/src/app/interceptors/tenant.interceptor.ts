import { HttpInterceptorFn } from '@angular/common/http';

export const tenantInterceptor: HttpInterceptorFn = (req, next) => {
  // In a real application, this would come from authentication state
  // For demo purposes, we'll default to tenant 1 (PathLab Pro Diagnostics)
  const tenantId = localStorage.getItem('tenantId') || '1';
  const userId = localStorage.getItem('userId') || 'tech1';

  const clonedRequest = req.clone({
    setHeaders: {
      'X-Tenant-Id': tenantId,
      'X-User-Id': userId
    }
  });

  return next(clonedRequest);
};
