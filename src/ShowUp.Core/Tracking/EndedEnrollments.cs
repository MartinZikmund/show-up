namespace ShowUp.Core.Tracking;

public static class EndedEnrollments
{
    extension(IActiveEnrollmentService enrollments)
    {
        /// <summary>An ended program from the history; null when there is none with this id, or it still runs.</summary>
        public async Task<ActiveEnrollment?> GetEndedAsync(Guid enrollmentId) =>
            (await enrollments.GetHistoryAsync()).FirstOrDefault(e => e.Id == enrollmentId && e.Enrollment.EndedAt is not null);
    }
}
