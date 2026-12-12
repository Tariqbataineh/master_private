  window.WusoolManagementValidation = function validateAccountInput(kind, input) {
    const errors = {};
    const value = (key) => String(input[key] || '').trim();
    if (value('name').length < 2 || value('name').length > 120)
      errors.name = 'Enter a name between 2 and 120 characters.';
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value('email')) || value('email').length > 254)
      errors.email = 'Enter a valid email address.';
    const phone = value('phone').replace(/[\s()-]/g, '');
    if (!/^(?:07[789]\d{7}|\+9627[789]\d{7}|\+\d{8,15})$/.test(phone))
      errors.phone =
        'Enter a Jordanian mobile number (07XXXXXXXX) or an international number starting with +.';
    if (value('city').length < 2 || value('city').length > 80)
      errors.city = 'Enter a city between 2 and 80 characters.';
    if (kind === 'organizations') {
      if (value('address').length < 3 || value('address').length > 250)
        errors.address = 'Enter an address between 3 and 250 characters.';
      if (!value('type')) errors.type = 'Select an organization type.';
      if (value('website')) {
        try {
          const url = new URL(value('website'));
          if (
            !['http:', 'https:'].includes(url.protocol) ||
            !url.hostname.includes('.') ||
            url.username ||
            url.password
          )
            throw Error();
        } catch {
          errors.website =
            'Enter a full website URL, such as https://example.com, or leave it empty.';
        }
      }
    }
    if (value('notes').length > 1000) errors.notes = 'Notes must be 1000 characters or fewer.';
    return errors;
  };
