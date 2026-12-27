# Requirements

- REQ-1 (event): When a file exists in the secrets directory, the TSQR.Common.WebApi package shall expose the content of the file as the setting whose name is the file name with each double underscore replaced by a colon.
- REQ-2 (event): When a file in the secrets directory and an environment variable define the same setting, the TSQR.Common.WebApi package shall return the value from the file.
- REQ-3 (state): While the environment variable for a setting is empty, the TSQR.Common.WebApi package shall return the value from the file for that setting.
- REQ-4 (event): When a secret file ends with a line break, the TSQR.Common.WebApi package shall exclude exactly one trailing line break from the value.
- REQ-5 (unwanted): If the secrets directory does not exist, then the TSQR.Common.WebApi package shall complete the configuration with the remaining settings and without an exception.
- REQ-6 (unwanted): If a secret file exists but cannot be read, then the TSQR.Common.WebApi package shall throw an exception so that the service does not start.
- REQ-7 (unwanted): If a secret is loaded or cannot be read, then the TSQR.Common.WebApi package shall write no log message and raise no exception message that contains the value of the secret.
- REQ-8 (ubiquitous): The TSQR.Common.WebApi package shall read secrets from the directory /run/secrets when the caller passes no directory.
- REQ-9 (unwanted): If the caller passes a null or whitespace directory, then the TSQR.Common.WebApi package shall throw an ArgumentException.
- REQ-10 (ubiquitous): The TSQR.Common.WebApi package shall declare the version 1.7.0.
